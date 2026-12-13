using System;
using System.Collections.Generic;
using System.Numerics;

// Les objets posés dans la région, et leur ramassage.
//  - Pièces : le long des sentiers (une tous les ~600 m), aux cols (selles du relief), et
//    aux lieux remarquables (sommets, décollages, atterrissages de précision) ; quelques « bourses » de 5 pièces, cachées ;
//  - Utilitaires : près des villages, décollages, refuges — réapparaissent 15 minutes après avoir été pris ;
//  - Collection : à des endroits remarquables, souvent hors sentier.
// Placement déterministe (même graine → mêmes endroits). Une pièce n'est jamais posée dans l'eau, ni dans un obstacle
// (bâtiment, arbre, rocher…) quand la liste d'obstacles est fournie, ni sur une pente trop raide pour un lieu.
namespace ChMickair.Sim
{
    /// <summary>Un objet posé dans le monde.</summary>
    public sealed class ItemSpawn
    {
        public string Key, Id;
        public Vector3 Pos;
        public bool Respawn;
        public double TakenAt = double.NegativeInfinity;
        /// <summary>Nombre de pièces (bourse) ; 1 pour tout le reste.</summary>
        public int Value = 1;
        /// <summary>Objet abandonné par le joueur (ramassable plus tard) : lien vers l'inventaire ; null pour un objet posé.</summary>
        public DroppedItem Dropped;
        /// <summary>Ramassé (objet abandonné repris) : ne réapparaît plus.</summary>
        public bool Gone;
        /// <summary>Le joueur vient de l'abandonner ici : pas de ramassage tant qu'il ne s'est pas éloigné.</summary>
        public bool Ignore;
    }

    public sealed class WorldItems
    {
        public const float PickupRadius = 2.5f;
        public const double RespawnS = 900.0;
        public const float CoinSpacing = 600f;
        /// <summary>Pièce des sentiers et des cols (v25) : reprise, elle réapparaît au même endroit après 10 min de jeu.</summary>
        public const double RespawnCoinS = 600.0;
        /// <summary>Une pièce qui revient n'apparaît qu'à au moins 30 m du joueur (jamais sous ses yeux).</summary>
        public const float CoinHideM = 30f;
        /// <summary>Écart entre deux endroits possibles pour la pièce spéciale, le long des sentiers (m).</summary>
        const float SpecialSpacingM = 90f;

        /// <summary>Cols : maille de recherche (m), écart de part et d'autre du col (m), dénivelé minimal de chaque côté
        /// (m) et écart minimal entre deux cols (m).</summary>
        public const float PassStepM = 100f, PassReachM = 400f, PassRiseM = 40f, PassSpacingM = 700f;

        /// <summary>Hauteur de la pièce au-dessus du sol (m) et rayon du corps testé pour les obstacles.</summary>
        const float CoinHeight = 0.6f, BodyRadius = 0.6f, WalkSlopeMin = 0.55f;

        /// <summary>Pièces de collection : id, lieu de référence, distance (m), angle (degrés).</summary>
        public static readonly (string Id, string Poi, float Dist, float Deg)[] CollectionSpots =
        {
            ("edelweiss", "dent_brise", 60f, 140f),
            ("eagle_feather", "pic_cumulus", 25f, 30f),
            ("quartz", "deco_brise", 220f, 80f),
            ("old_carabiner", "secret_corniche", 15f, 200f),
            ("postcard", "port_thermique", 40f, 300f),
            ("heart_stone", "atterro_port", 160f, 250f),
            ("old_vario", "deco_mont_venturi", 140f, 20f),
            ("ammonite", "mont_venturi", 120f, 230f),
            ("wind_ribbon", "deco_alpages", 45f, 100f),
            ("photo_1950", "saint_aile", 260f, 160f),
            // v33 : la cloche de Marcel tombe sur le sentier qui monte au Balcon caché, à 800 m de la Crête du Lac (≈ 1 h de marche
            // Naismith, sous 1 h 30) ; le Balcon reste au même endroit, et la cloche rapportée le révèle (Npcs, « bell_done »).
            ("bell", "deco_crete_lac", 800f, 180f),
            ("lost_glove", "deco_speedfly", 35f, 200f),   // v26 : le gant de Gaspard, au pied du couloir
            ("lost_ring", "atterro_ecole", 700f, 0f),     // v28 : la bague d'Odile, sur le sentier des Prés (chemin_pres, x≈2000 m)
        };

        /// <summary>Utilitaires : id, lieu, distance, angle.</summary>
        public static readonly (string Id, string Poi, float Dist, float Deg)[] UtilitySpots =
        {
            ("water", "saint_aile", 30f, 45f), ("bar", "saint_aile", 35f, 120f),
            ("water", "port_thermique", 30f, 60f), ("battery", "port_thermique", 50f, 200f),
            ("bar", "deco_alpages", 20f, 260f), ("cord", "deco_alpages", 30f, 10f),
            ("water", "deco_brise", 25f, 300f), ("cord", "deco_brise", 35f, 160f),
            ("bar", "deco_cumulus", 22f, 90f), ("battery", "deco_mont_venturi", 30f, 200f),
            ("water", "atterro_saint_aile", 25f, 0f), ("cord", "atterro_port", 30f, 90f),
        };

        /// <summary>Pièces aux lieux remarquables : lieu, distance (m), angle (°), valeur (pièces). Un lieu absent de la
        /// région (la Vallée ou les Falaises) est simplement ignoré. Sommets : deux pièces au pied, une plus loin ;
        /// décollages : deux pièces ; bourses cachées (5 pièces) aux décollages secrets et sur les Falaises ;
        /// atterrissages : une pièce à l'écart du cercle de précision (10 m) pour y conduire.</summary>
        public static readonly (string Poi, float Dist, float Deg, int Value)[] PlaceSpots =
        {
            // La Vallée
            ("pic_cumulus", 30f, 45f, 1), ("pic_cumulus", 30f, 225f, 1), ("pic_cumulus", 50f, 135f, 1),
            ("dent_brise", 30f, 45f, 1), ("dent_brise", 30f, 225f, 1), ("dent_brise", 50f, 135f, 1),
            ("mont_venturi", 30f, 45f, 1), ("mont_venturi", 30f, 225f, 1), ("mont_venturi", 50f, 135f, 1),
            ("deco_alpages", 25f, 180f, 2), ("deco_cumulus", 25f, 90f, 2),
            ("deco_brise", 25f, 0f, 2), ("deco_mont_venturi", 25f, 270f, 2),
            ("secret_corniche", 12f, 200f, 5), ("secret_balcon", 12f, 320f, 5),
            ("atterro_saint_aile", 22f, 300f, 1), ("atterro_saint_aile", 22f, 120f, 1),
            ("atterro_port", 22f, 60f, 1), ("atterro_port", 22f, 240f, 1),
            // Les Falaises
            ("deco_chamois", 25f, 90f, 2), ("deco_surplomb", 25f, 180f, 2),
            ("deco_plateau", 25f, 0f, 2), ("deco_crete", 25f, 270f, 2),
            ("deco_crete", 12f, 45f, 5), ("sommet_breche", 15f, 200f, 5),
            ("prairie_chute", 22f, 90f, 1), ("prairie_surplomb", 22f, 270f, 1), ("aire_plateau", 22f, 0f, 1),
            ("zone_grue", 22f, 180f, 1), ("zone_cheminee", 22f, 300f, 1), ("zone_antenne", 22f, 60f, 1),
            ("parc_ville", 22f, 200f, 1), ("pre_hameau", 22f, 100f, 1),
            ("pied_grue", 15f, 90f, 1), ("pied_cheminee", 15f, 270f, 1), ("pied_breche", 15f, 0f, 1),
            // Nouveaux sites (v26) : deux pièces à chaque décollage.
            ("deco_crete_lac", 25f, 90f, 2), ("deco_cross", 25f, 180f, 2), ("deco_ecole", 25f, 0f, 2),
            ("deco_speedfly", 25f, 270f, 2), ("deco_acro", 25f, 180f, 2),
        };

        public readonly RegionData Region;
        public readonly List<ItemSpawn> Spawns = new List<ItemSpawn>();
        readonly IObstacles _obstacles;
        readonly ulong _seed;
        /// <summary>Pièces qui reviennent (sentiers et cols) : mises à jour à chaque pas (UpdateRespawns).</summary>
        readonly List<ItemSpawn> _respawnCoins = new List<ItemSpawn>();
        /// <summary>Endroits accessibles où la pièce spéciale peut apparaître (ordre fixe : même graine → mêmes endroits).</summary>
        readonly List<Vector2> _specialSpots = new List<Vector2>();
        /// <summary>L'unique objet « pièce spéciale » : inactif tant qu'il n'est pas apparu (SpecialCoins).</summary>
        ItemSpawn _special;

        /// <param name="obstacles">Décor de collision de la région (bâtiments, arbres…) : les pièces n'y sont jamais posées.
        /// Null : pas de contrôle (tests sans décor).</param>
        public WorldItems(RegionData region, ulong seed = 7, IObstacles obstacles = null)
        {
            Region = region;
            _obstacles = obstacles;
            _seed = seed;
            var rng = new Rng(seed);
            // Pièces le long des sentiers.
            foreach (var t in region.Trails)
            {
                var pts = t.Points;
                float acc = CoinSpacing * 0.5f;
                int k = 0;
                for (int i = 1; i < pts.Length; i++)
                {
                    acc += Vector2.Distance(pts[i], pts[i - 1]);
                    if (acc >= CoinSpacing)
                    {
                        acc = 0f;
                        var dir = SimMath.SafeNormalize(pts[i] - pts[i - 1]);
                        float off = rng.RandfRange(2.5f, 6f);
                        float sign = rng.Randf() < 0.5f ? 1f : -1f;
                        var side = new Vector2(-dir.Y, dir.X) * off * sign;
                        if (Place(pts[i] + side, pts[i], false, out var at))
                            AddRespawnCoin("coin:" + t.Id + ":" + k, at);
                        k++;
                    }
                }
            }
            AddPasses();
            foreach (var spot in CollectionSpots)
                AddNear("col:" + spot.Id, spot.Id, spot.Poi, spot.Dist, spot.Deg, false, 1);
            int u = 0;
            foreach (var spot in UtilitySpots)
            {
                AddNear("util:" + u, spot.Id, spot.Poi, spot.Dist, spot.Deg, true, 1);
                u++;
            }
            int c = 0;
            foreach (var spot in PlaceSpots)
            {
                AddNear("spot:" + spot.Poi + ":" + c, "coin", spot.Poi, spot.Dist, spot.Deg, false, spot.Value);
                c++;
            }
            // Pièce spéciale (v25) : un seul objet, à un endroit valide dès le départ (il reste caché jusqu'à son apparition).
            BuildSpecialSpots();
            var first = _specialSpots.Count > 0 ? _specialSpots[0] : Vector2.Zero;
            _special = new ItemSpawn { Key = "special", Id = SpecialCoins.Id, Pos = new Vector3(first.X, Region.Hf.HeightAt(first.X, first.Y) + CoinHeight, first.Y) };
            Spawns.Add(_special);
        }

        /// <summary>Pièce des sentiers ou des cols (v25) : elle réapparaît après RespawnCoinS de temps de jeu, hors de vue.</summary>
        void AddRespawnCoin(string key, Vector2 xz)
        {
            Add(key, "coin", xz, true);
            _respawnCoins.Add(Spawns[Spawns.Count - 1]);
        }

        /// <summary>Endroits où la pièce spéciale peut apparaître (v25) : des points de sentier praticables, espacés, et les
        /// sommets et lieux cachés (accessibles au plus près). Calculé une fois, dans le même ordre à chaque lancement.</summary>
        void BuildSpecialSpots()
        {
            foreach (var t in Region.Trails)
            {
                var pts = t.Points;
                float acc = SpecialSpacingM;
                for (int i = 1; i < pts.Length; i++)
                {
                    acc += Vector2.Distance(pts[i], pts[i - 1]);
                    if (acc < SpecialSpacingM) continue;
                    acc = 0f;
                    if (Walkable(pts[i], true)) _specialSpots.Add(pts[i]);
                }
            }
            foreach (var p in Region.Pois)
            {
                if (p.Type != "summit" && !p.Secret) continue;
                var centre = new Vector2(p.X, p.Z);
                if (Place(centre + new Vector2(12f, 0f), centre, true, out var at)) _specialSpots.Add(at);
            }
        }

        /// <summary>Lieu de la carte le plus proche d'un point (null si la région n'en a pas).</summary>
        Poi NearestPoi(Vector2 xz)
        {
            Poi best = null;
            float bestD = float.MaxValue;
            foreach (var p in Region.Pois)
            {
                float d = Vector2.Distance(new Vector2(p.X, p.Z), xz);
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        /// <summary>Position à `dist` m du lieu, à l'angle `deg` (0 = nord, sens horaire), si le lieu existe dans la région.</summary>
        bool Around(string poiId, float dist, float deg, out Vector2 q, out Vector2 center)
        {
            var p = Region.Poi(poiId);
            q = center = default;
            if (p == null) return false;
            float a = deg * SimMath.Deg2Rad;
            center = new Vector2(p.X, p.Z);
            q = center + new Vector2(MathF.Sin(a), -MathF.Cos(a)) * dist;
            return true;
        }

        void AddNear(string key, string id, string poi, float dist, float deg, bool respawn, int value)
        {
            if (!Around(poi, dist, deg, out var q, out var center)) return;
            if (Place(q, center, id == "coin", out var at)) Add(key, id, at, respawn, value);
        }

        /// <summary>Lieu accessible le plus proche de `want` (ou, à défaut, en se rapprochant de `anchor`) : hors de l'eau,
        /// hors des obstacles et, pour un lieu (`spot`, pièce d'un lieu remarquable), sur un terrain praticable.</summary>
        bool Place(Vector2 want, Vector2 anchor, bool spot, out Vector2 at)
        {
            Vector2 q = want;
            for (int k = 0; k <= 8; k++)
            {
                if (Walkable(q, spot)) { at = q; return true; }
                q = Vector2.Lerp(q, anchor, 0.3f);
            }
            at = default;
            return false;
        }

        bool Walkable(Vector2 q, bool slopeCheck)
        {
            var hf = Region.Hf;
            if (!hf.Contains(q.X, q.Y, 2f)) return false;
            float h = hf.HeightAt(q.X, q.Y);
            if (h <= Region.LakeLevel + 1f) return false;   // dans le lac (ou sur ses rives)
            if (slopeCheck && hf.Normal(q.X, q.Y).Y < WalkSlopeMin) return false;
            if (_obstacles != null && _obstacles.Overlap(new Vector3(q.X, h + 0.8f, q.Y), BodyRadius, out _)) return false;
            return true;
        }

        /// <summary>Cols (selles) du relief : un point plus bas que ses deux voisins à PassReachM sur un axe, et plus haut
        /// que ses deux voisins sur l'autre axe (le passage entre deux reliefs). Recherche sur une maille de PassStepM,
        /// écartés d'au moins PassSpacingM ; une pièce par col, à l'endroit accessible le plus proche.</summary>
        void AddPasses()
        {
            var hf = Region.Hf;
            var chosen = new List<Vector2>();
            float x0 = hf.OriginX + PassReachM, x1 = hf.OriginX + hf.SizeM - PassReachM;
            float z0 = hf.OriginZ + PassReachM, z1 = hf.OriginZ + hf.SizeM - PassReachM;
            for (float x = x0; x <= x1; x += PassStepM)
                for (float z = z0; z <= z1; z += PassStepM)
                {
                    float h = hf.HeightAt(x, z);
                    if (h <= Region.LakeLevel + 1f) continue;
                    bool minX = hf.HeightAt(x - PassReachM, z) >= h + PassRiseM && hf.HeightAt(x + PassReachM, z) >= h + PassRiseM;
                    bool maxZ = hf.HeightAt(x, z - PassReachM) <= h - PassRiseM && hf.HeightAt(x, z + PassReachM) <= h - PassRiseM;
                    bool minZ = hf.HeightAt(x, z - PassReachM) >= h + PassRiseM && hf.HeightAt(x, z + PassReachM) >= h + PassRiseM;
                    bool maxX = hf.HeightAt(x - PassReachM, z) <= h - PassRiseM && hf.HeightAt(x + PassReachM, z) <= h - PassRiseM;
                    if (!((minX && maxZ) || (minZ && maxX))) continue;
                    var p = new Vector2(x, z);
                    bool near = false;
                    foreach (var c in chosen)
                        if (Vector2.Distance(c, p) < PassSpacingM) { near = true; break; }
                    if (!near) chosen.Add(p);
                }
            for (int k = 0; k < chosen.Count; k++)
                if (Place(chosen[k], chosen[k], false, out var at)) AddRespawnCoin("col:" + k, at);
        }

        void Add(string key, string id, Vector2 xz, bool respawn, int value = 1)
        {
            float y = Region.Hf.HeightAt(xz.X, xz.Y);
            Spawns.Add(new ItemSpawn { Key = key, Id = id, Pos = new Vector3(xz.X, y + CoinHeight, xz.Y), Respawn = respawn, Value = value });
        }

        /// <summary>Cet objet est-il présent dans le monde à l'instant t ?</summary>
        public bool IsAvailable(ItemSpawn s, double t, Inventory inv)
        {
            if (s.Dropped != null)
                return !s.Gone && (ItemCatalog.Kind(s.Id) != ItemKind.Collection || inv.Count(s.Id) == 0);
            if (s == _special) return SpecialState.Read(inv).Active;
            if (s.Respawn && ItemCatalog.Kind(s.Id) == ItemKind.Coin)
            {
                // Pièce qui revient (v25) : présente tant qu'elle n'a pas été prise ; reprise, elle attend son temps (UpdateRespawns).
                double back = inv.CoinBackAt(s.Key);
                return double.IsNaN(back) || back < 0.0;
            }
            if (s.Respawn) return t - s.TakenAt >= RespawnS;
            if (ItemCatalog.Kind(s.Id) == ItemKind.Collection) return inv.Count(s.Id) == 0;
            return !inv.IsTaken(s.Key);
        }

        /// <summary>Fontaine d'un hameau : une gourde qui réapparaît.</summary>
        public void AddFountain(string key, Vector3 pos) => Add("fountain:" + key, "water", SimMath.XZ(pos), true);

        /// <summary>Ramasse ce qui est à portée. Renvoie la liste des objets pris : une entrée par objet, et une entrée
        /// « coin » par pièce d'une bourse (la bourse ajoute sa valeur d'un coup). « full:&lt;id&gt; » : objet laissé faute
        /// de place dans le sac (il reste au sol).</summary>
        public List<string> Pickup(Vector3 pos, double t, Inventory inv)
        {
            var got = new List<string>();
            foreach (var s in Spawns)
            {
                var p = s.Pos;
                if (MathF.Abs(p.X - pos.X) > PickupRadius || MathF.Abs(p.Z - pos.Z) > PickupRadius)
                {
                    s.Ignore = false;   // loin : un objet abandonné ici redevient ramassable
                    continue;
                }
                if (new Vector2(p.X - pos.X, p.Z - pos.Z).Length() > PickupRadius)
                {
                    s.Ignore = false;
                    continue;
                }
                if (s.Ignore || !IsAvailable(s, t, inv)) continue;
                string id = s.Id;
                if (s == _special)
                {
                    // Pièce spéciale (v25) : sa valeur d'un coup ; le prochain tirage part de maintenant.
                    var st = SpecialState.Read(inv);
                    inv.Add("coin", st.Value);
                    st.Active = false;
                    st.Next = inv.PlayS + SpecialCoins.Gap(_seed, st.Idx);
                    st.Write(inv);
                    got.Add("special:" + st.Value);
                    continue;
                }
                if (ItemCatalog.Kind(id) == ItemKind.Coin)
                {
                    inv.Add(id, s.Value);
                    for (int k = 0; k < s.Value; k++) got.Add(id);
                    // Pièce des sentiers et des cols (v25) : elle reviendra ; les autres (lieux, bourses) sont prises une fois.
                    if (s.Respawn) inv.SetCoinBackAt(s.Key, inv.PlayS + RespawnCoinS);
                    else inv.MarkTaken(s.Key);
                    continue;
                }
                if (!inv.CanCarry(id) || !inv.Add(id))
                {
                    if (!got.Contains("full:" + id)) got.Add("full:" + id);
                    continue;
                }
                got.Add(id);
                if (s.Respawn) s.TakenAt = t;
                if (s.Dropped != null)
                {
                    s.Gone = true;
                    inv.Dropped.Remove(s.Dropped);
                }
            }
            return got;
        }

        /// <summary>Pièces qui reviennent (v25) : une pièce ramassée dont le temps de jeu est écoulé redevient présente, mais
        /// seulement si le joueur en est à au moins CoinHideM mètres (elle ne surgit pas sous ses yeux). Une fois présente, elle
        /// reste là jusqu'à ce qu'on la prenne. À appeler à chaque pas (ou toutes les dixièmes de seconde).</summary>
        public void UpdateRespawns(Vector3 viewer, Inventory inv)
        {
            double now = inv.PlayS;
            foreach (var s in _respawnCoins)
            {
                double back = inv.CoinBackAt(s.Key);
                if (double.IsNaN(back) || back < 0.0 || now < back) continue;
                float dx = s.Pos.X - viewer.X, dz = s.Pos.Z - viewer.Z;
                if (dx * dx + dz * dz < CoinHideM * CoinHideM) continue;
                inv.SetCoinBackAt(s.Key, -1.0);
            }
        }

        /// <summary>Issue d'un pas du calendrier des pièces spéciales : rien, une pièce vient d'apparaître (lieu le plus proche
        /// donné), ou la pièce en place a disparu.</summary>
        public enum SpecialEvent { None, Appeared, Expired }

        /// <summary>Calendrier de la pièce spéciale (v25, SpecialCoins) : fait apparaître la prochaine au temps prévu, la fait
        /// disparaître à son terme, et range l'état dans la progression. `near` : lieu le plus proche de l'apparition.</summary>
        public SpecialEvent TickSpecial(Inventory inv, out Poi near)
        {
            near = null;
            var st = SpecialState.Read(inv);
            double now = inv.PlayS;
            if (st.Active)
            {
                if (now < st.End) return SpecialEvent.None;
                st.Active = false;
                st.Next = st.End + SpecialCoins.Gap(_seed, st.Idx);
                st.Write(inv);
                return SpecialEvent.Expired;
            }
            if (now < st.Next || _specialSpots.Count == 0) return SpecialEvent.None;
            st.Spot = SpecialCoins.SpotIndex(_seed, st.Idx, _specialSpots.Count);
            st.Value = SpecialCoins.Value(_seed, st.Idx);
            st.Idx++;
            st.Active = true;
            st.End = now + SpecialCoins.LifetimeS;
            st.Write(inv);
            SyncSpecial(inv);
            near = NearestPoi(_specialSpots[st.Spot]);
            return SpecialEvent.Appeared;
        }

        /// <summary>Place l'objet « pièce spéciale » à l'endroit tiré (après une reprise de partie : même endroit).</summary>
        public void SyncSpecial(Inventory inv)
        {
            var st = SpecialState.Read(inv);
            if (!st.Active || st.Spot < 0 || st.Spot >= _specialSpots.Count) return;
            var q = _specialSpots[st.Spot];
            _special.Pos = new Vector3(q.X, Region.Hf.HeightAt(q.X, q.Y) + CoinHeight, q.Y);
        }

        /// <summary>Endroit (x, z) de la pièce spéciale en place (null si aucune).</summary>
        public Vector2? SpecialXZ(Inventory inv)
        {
            if (!SpecialState.Read(inv).Active) return null;
            return new Vector2(_special.Pos.X, _special.Pos.Z);
        }

        /// <summary>Abandonne sur place (à `pos`) un objet du sac : il reste au sol, ramassable plus tard. Le joueur ne le
        /// reprend pas tant qu'il ne s'est pas éloigné. Renvoie l'objet posé, ou null si le sac n'en a pas.</summary>
        public ItemSpawn Drop(string id, Vector3 pos, Inventory inv)
        {
            if (!inv.TakeOut(id)) return null;
            var d = new DroppedItem { Region = Region.Id, Id = id, X = pos.X, Z = pos.Z };
            inv.Dropped.Add(d);
            return AddDroppedSpawn(d);
        }

        /// <summary>Remet en place un objet abandonné (sauvegarde) : à la reprise de la région.</summary>
        public ItemSpawn AddDroppedSpawn(DroppedItem d)
        {
            Add("drop:" + Spawns.Count, d.Id, new Vector2(d.X, d.Z), false);
            var s = Spawns[Spawns.Count - 1];
            s.Dropped = d;
            s.Ignore = true;
            return s;
        }

        /// <summary>Objet du sac que le joueur ne peut pas prendre (sac plein) à portée : son identifiant, sinon « ».</summary>
        public string FullAt(Vector3 pos, double t, Inventory inv)
        {
            foreach (var s in Spawns)
            {
                if (s.Ignore || !IsAvailable(s, t, inv) || ItemCatalog.Kind(s.Id) == ItemKind.Coin) continue;
                if (new Vector2(s.Pos.X - pos.X, s.Pos.Z - pos.Z).Length() > PickupRadius) continue;
                if (!inv.CanCarry(s.Id)) return s.Id;
            }
            return "";
        }
    }
}
