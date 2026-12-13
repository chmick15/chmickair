using System;
using System.Collections.Generic;
using System.Numerics;

// Disposition du monde : OÙ sont les maisons, églises, abris, gares, pylônes,
// arrêts de navette, manches à air, croix, panneaux, balises et arbres.
//
// Explication
// -----------
// Dans la version Godot, ces positions étaient calculées par le code
// d'AFFICHAGE (landmarks.gd, forest.gd, npc_view.gd, cable_car_view.gd,
// trails_view.gd). Problème : la simulation (marche, vol) ne les connaissait
// pas, on pouvait donc traverser une maison ou un sapin. Ici, la disposition
// est calculée UNE fois, dans la simulation, de façon déterministe (graines
// fixes, mêmes règles que Godot autant que possible) ; le rendu Unity lit ces
// listes et le champ d'obstacles (ObstacleField) en dérive ses formes de
// collision : rendu et collisions partagent exactement les mêmes positions.
//
// Règles de placement (dans l'ordre) :
//  1. Zones à garder libres : aires de décollage (on court dans la pente !),
//     terrains d'atterrissage, arrêts de navette, quais des gares, personnages.
//  2. Objets imposés par la simulation : gares et pylônes du téléphérique,
//     personnages (Npcs) et leurs abris (tournés autour du personnage pour ne
//     pas mordre sur un sentier).
//  3. Villages (église d'abord, puis ~34 chalets sur replat, pente < 0,18,
//     espacés de 20 m) et hameaux (chalets + fontaine).
//  4. Petits objets : arrêts de navette, manches à air, croix de sommet,
//     poteaux indicateurs, balises de sentier.
//  5. Forêt : PROCÉDURALE (ForestField). Rien n'est rangé arbre par arbre : chaque
//     cellule de 16 m définit ses arbres à la demande, à partir de la densité de
//     forêt, de l'altitude et d'un hash de cellule. Ce fichier fournit seulement le
//     prédicat d'exclusion (sentiers, bâtiments, zones libres) évalué à la génération.
//
// Règle d'or : AUCUN objet ne touche un sentier (marge de passage autour de
// l'axe) ni une zone libre. Le suivi d'itinéraire ne peut donc jamais être
// bloqué par le décor (vérifié par les tests).
//
// Pratique : new WorldLayout(region, trails, npcs, hamlets, cable, shuttle),
// puis lire Buildings, Props, Pylons, Cables, Forest (ForestField) et Obstacles (IObstacles).
namespace ChMickair.Sim
{
    public enum BuildingKind { Chalet, Church, Hut, CableStation, Fountain, ChairStation, Refuge }

    /// <summary>Bâtiment. Pos = pied (point le plus bas de l'emprise, un peu enterré) ;
    /// repère local : +z → (sin Yaw, 0, cos Yaw), +x → (cos Yaw, 0, −sin Yaw).</summary>
    public sealed class Building
    {
        public string Id = "", Group = "";
        public BuildingKind Kind;
        public Vector3 Pos;
        public float Yaw;
        public Vector3 Scale = Vector3.One;
        /// <summary>Variante de couleurs (chalets : 0, 1, 2).</summary>
        public int Variant;
        /// <summary>Demi-dimensions de l'emprise au sol (x, z locaux), toit compris (m).</summary>
        public Vector2 HalfFootprint;
        /// <summary>Hauteur totale au-dessus de Pos (m).</summary>
        public float Height;
        public Quaternion Rotation => Quaternion.CreateFromAxisAngle(Vector3.UnitY, Yaw);
    }

    public enum TreeSpecies { Spruce, Larch, Pine, Broadleaf }

    /// <summary>Arbre. Pos = pied du tronc au niveau du sol.</summary>
    public struct TreeInstance
    {
        public Vector3 Pos;
        public float Yaw;
        public TreeSpecies Species;
        /// <summary>Hauteur totale (m).</summary>
        public float Height;
        public float TrunkRadius;
        /// <summary>Hauteur du bas de la couronne (m au-dessus du sol).</summary>
        public float CrownBase;
        /// <summary>Rayon maximal de la couronne (m).</summary>
        public float CrownRadius;
        /// <summary>Variation de teinte (−0,06..0,06), comme forest.gd.</summary>
        public float Tint;
    }

    /// <summary>Plaza : disque de pavés autour de la fontaine d'un hameau (décor, sans collision) ; Bench : banc (décor).</summary>
    public enum PropKind { Windsock, SummitCross, BusStop, Signpost, Waymark, Person, Plaza, Bench, Parking }

    /// <summary>Petit objet. Pos = pied, au sol.</summary>
    public sealed class Prop
    {
        public string Id = "";
        public PropKind Kind;
        public Vector3 Pos;
        public float Yaw;
        /// <summary>Texte ou référence : nom de l'arrêt, id du lieu, id du personnage…</summary>
        public string Ref = "";
        /// <summary>Parking (v33) : quatre coins de la dalle, au sol (repère de la simulation) ; null sinon.</summary>
        public Vector3[] Corners;
    }

    /// <summary>Pylône en treillis : pied au sol, sommet = point du câble.</summary>
    public sealed class Pylon
    {
        public Vector3 Ground, Top;
        public float Yaw;
        /// <summary>Hauteur de la structure (m).</summary>
        public float Height;
        public float BaseHalfWidth, TopHalfWidth;
        /// <summary>Pylône de télésiège (tube et balanciers) et non de téléphérique (treillis, v33).</summary>
        public bool Chair;
    }

    /// <summary>Portée de câble (droite, sans flèche, comme cable_car_view.gd).</summary>
    public struct CableSpan
    {
        public Vector3 A, B;
        public bool Up;
    }

    /// <summary>Caillou au sol (décor, franchissable).</summary>
    public struct RockInstance
    {
        public Vector3 Pos;
        public float Scale, Yaw;
    }

    public sealed class WorldLayout
    {
        // --- Règles (m) ---
        /// <summary>Rien en dessous de 2,2 m ne doit approcher l'axe d'un sentier à moins de ça.</summary>
        public const float TrailClearance = 1.5f;
        /// <summary>Arbres (v27) : contour du tronc ou de la couronne à au moins 2 m de l'axe d'un sentier, coudes compris.</summary>
        public const float TreeTrailClearance = 2f;
        /// <summary>Les bâtiments laissent un peu plus de place (sentier + bas-côté).</summary>
        public const float BuildingTrailClearance = 2.5f;
        /// <summary>Balises (v27) : piquet à au moins 3 m de l'axe du tracé, et jamais dans un coude (virage de plus de 20°
        /// à moins de 10 m) : une balise dans un coude bloquait le passage au tournant.</summary>
        public const float WaymarkTrailM = 3f;
        public const float WaymarkBendM = 10f;
        /// <summary>Hauteur libre au-dessus d'un sentier (une couronne plus haute peut le surplomber).</summary>
        public const float HeadRoom = 2.2f;
        public const float HouseSpacing = 20f;
        public const float MaxHouseGradient = 0.18f;
        public const float WaymarkEvery = 150f;
        public const float RockCell = 1.6f;
        /// <summary>Rayon des câbles pour les collisions (m).</summary>
        public const float CableRadius = 0.05f;
        /// <summary>Échelle du bâtiment des compétitions (abri de l'organisateur, jalon 16).</summary>
        public const float HallScale = 1.5f;

        public readonly RegionData Region;
        public readonly List<Building> Buildings = new List<Building>();
        public readonly List<Prop> Props = new List<Prop>();
        public readonly List<Pylon> Pylons = new List<Pylon>();
        public readonly List<CableSpan> Cables = new List<CableSpan>();
        /// <summary>Cheminées qui fument (3 premières maisons de chaque village / hameau).</summary>
        public readonly List<Vector3> Chimneys = new List<Vector3>();
        /// <summary>Hameau → position de la gourde de la fontaine (à côté du bassin).</summary>
        public readonly Dictionary<string, Vector3> FountainItems = new Dictionary<string, Vector3>();
        /// <summary>Forêt procédurale : arbres définis par cellule (ForestField.Cell), sans liste.</summary>
        public readonly ForestField Forest;
        /// <summary>Formes de collision de tout le décor.</summary>
        public readonly ObstacleField Obstacles = new ObstacleField();

        readonly TrailNetwork _trails;
        readonly TrailIndex _trailIndex;
        /// <summary>Clairières sans arbre (centre, rayon en m) : personnages et hameaux ajoutés en v26. Seule la forêt les respecte.</summary>
        readonly List<(Vector2 C, float R)> _clearings = new List<(Vector2 C, float R)>();
        /// <summary>Personnages (v26) dont l'abri et la place restent en prairie, et rayon de la clairière (m).</summary>
        static readonly string[] ClearedNpcs = { "mathilde", "ramon", "gaspard", "elena", "bruno", "chus", "nieves", "odile", "chusin", "elias", "adan", "julia", "flavie", "lima", "aubin" };
        static readonly string[] ClearedHamlets = { "hameau_crete", "hameau_pres", "hameau_cross" };
        const float ClearingNpcM = 20f, ClearingHamletM = 35f;
        /// <summary>Couloir du Speedfly (v33) : bande sans arbre (segment A–B, demi-largeur W en m), suivie par la forêt.</summary>
        /// <summary>V33-VALIDATION : bande sans arbre devant chaque décollage (longueur, demi-largeur, m).</summary>
        public const float TakeoffRunClearM = 170f, TakeoffRunHalfM = 18f;
        readonly List<(Vector2 A, Vector2 B, float W)> _strips = new List<(Vector2 A, Vector2 B, float W)>();
        /// <summary>Couloir du Speedfly (v33, lot V33-SPEEDFLY-2) : lieu « deco_couloir_speedfly » (pente raide au-dessus du hameau
        /// de la Brise), ligne de pente de −40 m (départ) à +1 135 m (au-delà du posé à 1 075 m), demi-largeur 60 m : 120 m garantis
        /// sans arbre (la pente est déjà en prairie ; la bande protège le tracé si la forêt change). Plus large que la largeur utile
        /// (60 m) : l'aile d'une Cometa 1 déborde de ±7 m, et le pilote vire en S jusqu'à 40-50 m de la ligne. L'ancien couloir
        /// (deco_speedfly, devenu « Balcon des Prés », 12° de pente) n'a plus de bande : aucun défi n'y vole en rase-mottes.</summary>
        public const string SpeedflySiteId = "deco_couloir_speedfly";
        /// Lot V33-SPEEDFLY-DECO : le départ est descendu de 232 m dans la pente ; la bande garde la même emprise au sol
        /// (−275 m à +903 m du nouveau départ, soit l'ancien −43 → +1 135 m), décalée de 12 m comme la ligne.
        public const float SpeedflyCorridorHalfM = 60f, SpeedflyCorridorFromM = -275f, SpeedflyCorridorToM = 903f;
        /// <summary>Posé du couloir (StageCatalog.SpeedflyTargetM, même valeur, test de cohérence) : clairière de 40 m de rayon.</summary>
        public const float SpeedflyLandingM = 843f, SpeedflyLandingClearM = 40f;
        /// <summary>Balises du slalom (StageCatalog : 200 m, 400 m, 600 m sur la ligne, à ±90 m) : chacune est dans une clairière
        /// de 60 m de rayon, car l'aile déborde et le pilote vire au-delà de la bande. Mêmes valeurs que StageCatalog (test de cohérence).</summary>
        public const float SpeedflyGateStepM = 200f, SpeedflyGateLatM = 90f, SpeedflyGateClearM = 60f;
        readonly FootGrid _reserved = new FootGrid(64f);

        /// <summary>Télésièges (v33) : par défaut, ceux de ChairliftCatalog. Le téléphérique est `cable`.</summary>
        public readonly List<CableCar> Chairs = new List<CableCar>();

        public WorldLayout(RegionData region, TrailNetwork trails, Npcs npcs, Hamlets hamlets, CableCar cable, Shuttle shuttle,
                           IList<CableCar> chairs = null)
        {
            Region = region;
            if (chairs == null)
            {
                chairs = new List<CableCar>();
                foreach (var spec in ChairliftCatalog.All()) chairs.Add(new CableCar(region, spec));
            }
            Chairs.AddRange(chairs);
            _trails = trails;
            _trailIndex = new TrailIndex(region);
            // Les itinéraires commencent / finissent hors du tracé : du nœud de sentier le
            // plus proche jusqu'à l'arrêt de navette ou au lieu. Ces raccords sont protégés
            // comme des sentiers.
            foreach (var (a, b) in Connectors(region, trails, shuttle)) _trailIndex.Add(a, b);
            ReserveFreeZones(npcs, shuttle, cable);
            foreach (var chair in Chairs) ReserveChairLine(chair);
            // Prairies (v26) : pas d'arbre autour des nouveaux personnages et des nouveaux hameaux (la forêt n'y entre pas).
            foreach (var h in hamlets.List)
                if (Array.IndexOf(ClearedHamlets, h.Id) >= 0) _clearings.Add((SimMath.XZ(h.Pos), ClearingHamletM));
            ClearSpeedflyCorridor();
            BuildCableCar(cable, "", false);
            foreach (var chair in Chairs) BuildCableCar(chair, "lift:" + chair.Spec.Id + ":", true);
            BuildNpcs(npcs);
            foreach (var p in region.Pois)
                if (p.Type == "village")
                    BuildVillage(p.Id, Ground(new Vector2(p.X, p.Z)), 34, 320f, true);
            foreach (var h in hamlets.List)
            {
                BuildVillage(h.Id, h.Pos, h.Houses, 120f, false);
                BuildFountain(h);
                BuildHamletDecor(h);
            }
            // v28 : le raccord hameau → sentier (gourde → nœud le plus proche) est protégé comme celui des arrêts :
            // pas d'arbre sur le chemin de marche, sinon le suivi ne peut pas y mener (TrailNetwork.AddHamlets).
            foreach (var h in hamlets.List)
                if (FountainItems.TryGetValue(h.Id, out var arrival))
                    _trailIndex.Add(SimMath.XZ(arrival), SimMath.XZ(trails.NodePosition(trails.NearestNode(arrival))));
            foreach (var s in shuttle.StopList) BuildBusStop(s);
            foreach (var c in SummitChallenges.All()) BuildParking(c);
            BuildPoiProps();
            BuildSignposts();
            BuildWaymarks();
            Forest = new ForestField(region, AcceptTree);
            Obstacles.Forest = Forest;
            Obstacles.Build();
        }

        /// <summary>Raccords hors tracé des itinéraires : arrêt de navette ↔ nœud le plus proche,
        /// lieu ↔ nœud le plus proche (si à moins de 30 m, comme TrailNetwork).</summary>
        public static List<(Vector2 A, Vector2 B)> Connectors(RegionData region, TrailNetwork trails, Shuttle shuttle)
        {
            var list = new List<(Vector2, Vector2)>();
            foreach (var s in shuttle.StopList)
                list.Add((SimMath.XZ(s.Pos), SimMath.XZ(trails.NodePosition(trails.NearestNode(s.Pos)))));
            foreach (var p in region.Pois)
            {
                var pos = new Vector3(p.X, p.Y, p.Z);
                int n = trails.NearestNode(pos);
                if (n >= 0 && Vector3.Distance(trails.NodePosition(n), pos) < 30f)
                    list.Add((new Vector2(p.X, p.Z), SimMath.XZ(trails.NodePosition(n))));
            }
            return list;
        }

        public int CountBuildings(BuildingKind k) => Buildings.FindAll(b => b.Kind == k).Count;
        public int CountProps(PropKind k) => Props.FindAll(p => p.Kind == k).Count;

        /// <summary>Distance horizontale d'une emprise (rectangle tourné) au sentier le plus proche (m).</summary>
        public float TrailDistance(Vector2 center, float yaw, Vector2 half)
            => _trailIndex.Distance(Foot.Rect(center, yaw, half), 60f);

        // =============================================================== couloir du speedfly (v33)

        /// <summary>Couloir du Speedfly : bande sans arbre le long de la ligne de pente du lieu (SpeedflySiteId). Seule la forêt
        /// la respecte (comme les clairières) ; le tracé du relief ne change pas.</summary>
        void ClearSpeedflyCorridor()
        {
            var site = Region.Poi(SpeedflySiteId);
            if (site == null) return;
            float h = site.HeadingDeg * SimMath.Deg2Rad;
            var fwd = new Vector2(MathF.Sin(h), -MathF.Cos(h));
            var o = new Vector2(site.X, site.Z);
            _strips.Add((o + fwd * SpeedflyCorridorFromM, o + fwd * SpeedflyCorridorToM, SpeedflyCorridorHalfM));
            var right = new Vector2(-fwd.Y, fwd.X);
            for (int k = 0; k < 3; k++)
            {
                float lat = k % 2 == 0 ? SpeedflyGateLatM : -SpeedflyGateLatM;
                _clearings.Add((o + fwd * (SpeedflyGateStepM * (k + 1)) + right * lat, SpeedflyGateClearM));
            }
            _clearings.Add((o + fwd * SpeedflyLandingM, SpeedflyLandingClearM));
        }

        /// <summary>Distance d'un point au segment [a, b] (m).</summary>
        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float len2 = Vector2.Dot(ab, ab);
            float u = len2 > 1e-9f ? SimMath.Clamp(Vector2.Dot(p - a, ab) / len2, 0f, 1f) : 0f;
            return Vector2.Distance(p, a + ab * u);
        }

        // =============================================================== zones libres

        void ReserveFreeZones(Npcs npcs, Shuttle shuttle, CableCar cable)
        {
            foreach (var p in Region.Pois)
            {
                var c = new Vector2(p.X, p.Z);
                switch (p.Type)
                {
                    case "takeoff":
                    {
                        // Aire d'envol : on étale la voile au-dessus du point, on court vers l'aval.
                        float h = p.HeadingDeg * SimMath.Deg2Rad;
                        var down = new Vector2(MathF.Sin(h), -MathF.Cos(h));
                        _reserved.Add(Foot.Circle(c, 15f));
                        _reserved.Add(Foot.Rect(c + down * 25f, MathF.Atan2(down.X, down.Y), new Vector2(15f, 25f)));
                        // V33-VALIDATION : course et montée sans arbre jusqu'à TakeoffRunClearM (forêt seulement). Sur les pentes douces
                        // (Acro, Crête du Lac), la voile quitte le sol vers 60-70 m et passe 15 m vers 120 m : la forêt commençait à 50 m,
                        // le pilote finissait dans un arbre à chaque décollage sans vent.
                        _strips.Add((c, c + down * TakeoffRunClearM, TakeoffRunHalfM));
                        break;
                    }
                    case "landing":
                        _reserved.Add(Foot.Circle(c, MathF.Max(p.Radius, 50f)));
                        break;
                    default:
                        _reserved.Add(Foot.Circle(c, 8f));
                        break;
                }
            }
            foreach (var s in shuttle.StopList) _reserved.Add(Foot.Circle(SimMath.XZ(s.Pos), 3f));
            foreach (var id in npcs.Ids)
            {
                _reserved.Add(Foot.Circle(SimMath.XZ(npcs.Positions[id]), 1.5f));
                if (Array.IndexOf(ClearedNpcs, id) >= 0) _clearings.Add((SimMath.XZ(npcs.Positions[id]), ClearingNpcM));
            }
            // Quais des gares et leurs rampes (on y marche : pas d'obstacle, mais rien d'autre dessus).
            foreach (var (st, fwd) in Stations(cable))
                _reserved.Add(Foot.Rect(SimMath.XZ(st) + fwd * 1.5f, YawOf(fwd), new Vector2(9f, 12f)));
        }

        /// <summary>Refuge du Cumulus (v33) : gîte en pierre et bois, bâtiment seul (le gardien le tient, à l'est, BuildNpcs).
        /// Corps de 14 × 11 m, dégagé d'arbres sur 26 m (terrasse et accès).</summary>
        void BuildRefuge(Vector2 xz, Vector3 pos)
        {
            const float yaw = 0f;
            // Sur une pente, le pied est au point le plus bas de l'emprise : le soubassement descend jusqu'au sol partout
            // (pas de vide côté aval). Le côté amont est enterré.
            float low = float.MaxValue;
            for (float dx = -7f; dx <= 7f; dx += 1f)
                for (float dz = -5.5f; dz <= 5.5f; dz += 1f)
                    low = MathF.Min(low, Region.Hf.HeightAt(xz.X + dx, xz.Y + dz));
            pos = new Vector3(pos.X, low - 0.05f, pos.Z);
            Buildings.Add(new Building
            {
                Id = "refuge", Group = RefugeRules.GuardianId, Kind = BuildingKind.Refuge, Pos = pos, Yaw = yaw,
                HalfFootprint = new Vector2(7f, 5.5f), Height = 7.5f,
            });
            int o = Obstacles.AddOwner("refuge");
            var L = new Local(pos, yaw);
            Obstacles.AddBox(o, ObstacleKind.Building, L.P(0, 3.5f, 0), yaw, new Vector3(7f, 3.5f, 5.5f));
            _clearings.Add((xz, 26f));
            _reserved.Add(Foot.Rect(xz, yaw, new Vector2(7.6f, 6.1f)));
        }

        /// <summary>Télésiège (v33) : gares réservées (comme le téléphérique) et corridor de 6 m sans arbre sous la ligne.</summary>
        void ReserveChairLine(CableCar chair)
        {
            foreach (var (st, fwd) in Stations(chair))
                _reserved.Add(Foot.Rect(SimMath.XZ(st) + fwd * 1.5f, YawOf(fwd), new Vector2(9f, 12f)));
            for (int i = 1; i < chair.Path.Count; i++)
                _strips.Add((SimMath.XZ(chair.Path[i - 1]), SimMath.XZ(chair.Path[i]), ChairCorridorM));
        }

        /// <summary>Recul (m) du bâtiment du refuge par rapport à son lieu (la terrasse, en +z, reste face au sentier).</summary>
        public const float RefugeSetbackM = 8f;

        /// <summary>Demi-largeur (m) du corridor sans arbre sous un télésiège.</summary>
        public const float ChairCorridorM = 6f;

        static (Vector3, Vector2)[] Stations(CableCar cable)
        {
            var d0 = cable.DirAt(0f);
            var d1 = -cable.DirAt(cable.Length);
            return new[]
            {
                (cable.Bottom, SimMath.SafeNormalize(new Vector2(d0.X, d0.Z))),
                (cable.Top, SimMath.SafeNormalize(new Vector2(d1.X, d1.Z))),
            };
        }

        // =============================================================== téléphérique

        /// Gares (cable_car_view.gd _build_station) : le quai (0,5 m de haut) est
        /// praticable par sa rampe (CableCar.DeckLevel) et n'est pas un obstacle ; le
        /// bâtiment, les poteaux, la roue et l'auvent en sont. Pylônes : 4 montants + noyau en tronc de cône +
        /// traverse ; câbles : deux capsules par portée, écartées de LineGap.
        void BuildCableCar(CableCar cable, string prefix, bool chair)
        {
            int k = 0;
            foreach (var (st, fwd) in Stations(cable))
            {
                float yaw = YawOf(fwd);
                // Téléphérique : ids « station:bottom » / « station:top » (inchangés) ; télésièges : « lift:<id>:bottom ».
                string id = (prefix == "" ? "station:" : prefix) + (k++ == 0 ? "bottom" : "top");
                var b = new Building
                {
                    Id = id, Group = chair ? "chair" : "cable", Kind = chair ? BuildingKind.ChairStation : BuildingKind.CableStation,
                    Pos = st, Yaw = yaw,
                    HalfFootprint = new Vector2(8.5f, 10f), Height = 11.1f,
                };
                Buildings.Add(b);
                int o = Obstacles.AddOwner(id);
                var L = new Local(st, yaw);
                Obstacles.AddBox(o, ObstacleKind.Building, L.P(0, 3.5f, -6f), yaw, new Vector3(8f, 3.5f, 3f));
                Obstacles.AddBox(o, ObstacleKind.Building, L.P(0, 7.25f, -6f), yaw, new Vector3(8.5f, 0.25f, 3.7f));
                foreach (float x in new[] { -6.5f, 6.5f })
                    foreach (float z in new[] { -2.5f, 8f })
                        Obstacles.AddBox(o, ObstacleKind.Building, L.P(x, 5.25f, z), yaw, new Vector3(0.25f, 5.25f, 0.25f));
                Obstacles.AddBox(o, ObstacleKind.Building, L.P(0, 4f, 3f), yaw, new Vector3(0.3f, 4f, 0.3f));
                Obstacles.AddCylinder(o, ObstacleKind.Building, L.P(0, 0, 3f), CableCar.LineGap * 0.5f + 0.2f, 7.825f, 8.175f);
                // Auvent légèrement incliné (0,06 rad) : boîte épaissie qui l'englobe.
                Obstacles.AddBox(o, ObstacleKind.Building, L.P(0, 10.6f, 2.8f), yaw, new Vector3(7.5f, 0.64f, 6.5f));
                Obstacles.AddBox(o, ObstacleKind.Building, L.P(0, 10.1f, 9.3f), yaw, new Vector3(7.7f, 0.45f, 0.15f));
            }
            for (int i = 1; i < cable.Path.Count - 1; i++)
            {
                var top = cable.Path[i];
                var d = cable.Path[i + 1] - cable.Path[i - 1];
                float yaw = YawOf(SimMath.SafeNormalize(new Vector2(d.X, d.Z)));
                float g = Region.Hf.HeightAt(top.X, top.Z);
                float h = top.Y - g - 0.6f;
                float bw = SimMath.Clamp(h * 0.11f, 1.4f, 3.6f);
                const float tw = 0.7f;
                var ground = new Vector3(top.X, g, top.Z);
                Pylons.Add(new Pylon { Ground = ground, Top = top, Yaw = yaw, Height = h, BaseHalfWidth = bw, TopHalfWidth = tw, Chair = chair });
                int o = Obstacles.AddOwner("pylon:" + prefix + i);
                var L = new Local(ground, yaw);
                foreach (var c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) })
                {
                    Obstacles.AddCapsule(o, ObstacleKind.Pylon, L.P(c.X * bw, -1f, c.Y * bw), L.P(c.X * tw, h, c.Y * tw), 0.16f);
                    Obstacles.AddBox(o, ObstacleKind.Pylon, L.P(c.X * bw, -0.6f, c.Y * bw), yaw, new Vector3(0.6f, 1f, 0.6f));
                }
                // Noyau : entretoises et croisillons, englobés dans un tronc de cône
                // dont le rayon est la demi-largeur (milieu des faces du treillis).
                Obstacles.AddFrustum(o, ObstacleKind.Pylon, ground, bw, -1f, tw, h);
                Obstacles.AddBox(o, ObstacleKind.Pylon, L.P(0, h + 0.05f, 0), yaw, new Vector3((CableCar.LineGap + 2.6f) * 0.5f, 0.25f, 0.3f));
                foreach (float sx in new[] { -1f, 1f })
                    Obstacles.AddBox(o, ObstacleKind.Pylon, L.P(sx * CableCar.LineGap * 0.5f, h + 0.3f, 0), yaw, new Vector3(0.175f, 0.15f, 1.6f));
                _reserved.Add(Foot.Rect(new Vector2(top.X, top.Z), yaw, new Vector2(bw + 0.6f, bw + 0.6f)));
            }
            int cableOwner = Obstacles.AddOwner("cable:" + prefix);
            foreach (bool up in new[] { true, false })
            {
                float off = CableCar.LineGap * 0.5f * (up ? 1f : -1f);
                for (int i = 1; i < cable.Path.Count; i++)
                {
                    var a = cable.Path[i - 1];
                    var b = cable.Path[i];
                    var d = SimMath.SafeNormalize(b - a);
                    var right = SimMath.SafeNormalize(new Vector3(-d.Z, 0f, d.X)) * off;
                    Cables.Add(new CableSpan { A = a + right, B = b + right, Up = up });
                    Obstacles.AddCapsule(cableOwner, ObstacleKind.Cable, a + right, b + right, CableRadius);
                }
            }
        }

        // =============================================================== personnages

        /// npc_view.gd : le personnage et, derrière lui, son abri (chalet à l'échelle
        /// 0,58 sur un soubassement de pierre), façade tournée vers lui. Godot posait
        /// l'abri plein sud ; ici on tourne l'abri autour du personnage (pas de 45°)
        /// jusqu'à trouver une place qui ne mord ni sur un sentier ni sur une zone libre.
        void BuildNpcs(Npcs npcs)
        {
            foreach (var id in npcs.Ids)
            {
                var p = npcs.Positions[id];
                int o = Obstacles.AddOwner("npc:" + id);
                Props.Add(new Prop { Id = "npc:" + id, Kind = PropKind.Person, Pos = p, Ref = id });
                Obstacles.AddCylinder(o, ObstacleKind.Person, p, 0.3f, 0f, 1.8f);
                // L'organisateur a le bâtiment des compétitions : abri plus grand, posé à l'écart du personnage.
                // v33 : le gardien du refuge est dans le refuge (bâtiment propre, pas un abri).
                if (id == RefugeRules.GuardianId)
                {
                    // Le lieu (POI) est sur la terrasse ; le bâtiment est 8 m en arrière (hors de l'accès du sentier).
                    var rp = Region.PoiPosition(RefugeRules.PoiId);
                    var rc = new Vector2(rp.X, rp.Z - RefugeSetbackM);
                    BuildRefuge(rc, new Vector3(rc.X, Region.Hf.HeightAt(rc.X, rc.Y), rc.Y));
                    continue;
                }
                bool hall = id == Npcs.Organiser;
                float s = hall ? HallScale : 0.58f;
                var half = new Vector2(5.7f * s, 7.45f * s);
                float reach = hall ? half.Y + 2.5f : 6.5f;
                float yaw = 0f;
                for (int k = 0; k < 8; k++)
                {
                    float y = k * MathF.PI / 4f;
                    var c = SimMath.XZ(p) + Rot(new Vector2(0, reach), y);
                    var f = Foot.Rect(c, y, half + new Vector2(0.3f, 0.3f));
                    if (_trailIndex.Distance(f, 30f) >= BuildingTrailClearance && _reserved.Free(f, 0f, false))
                    {
                        yaw = y;
                        break;
                    }
                }
                var hc = SimMath.XZ(p) + Rot(new Vector2(0, reach), yaw);
                var pos = new Vector3(hc.X, p.Y, hc.Y);
                string hid = "hut:" + id;
                Buildings.Add(new Building
                {
                    Id = hid, Group = id, Kind = BuildingKind.Hut, Pos = pos, Yaw = yaw, Scale = new Vector3(s),
                    Variant = id == "lucie" ? 1 : 0, HalfFootprint = half, Height = 10.85f * s,
                });
                int ho = Obstacles.AddOwner(hid);
                AddChaletShapes(ho, pos, yaw, s, s);
                Obstacles.AddBox(ho, ObstacleKind.Building, new Local(pos, yaw).P(0, -1.2f, 0), yaw, new Vector3(2.8f, 1.5f, 3.6f));
                _reserved.Add(Foot.Rect(hc, yaw, half));
            }
        }

        // =============================================================== villages

        /// landmarks.gd _build_village : chalets sur terrain plat autour du centre,
        /// faîtage dans le sens de la pente, jamais sur un sentier ni dans le lac ;
        /// une église (posée d'abord, pour que les maisons l'évitent).
        void BuildVillage(string id, Vector3 center, int count, float spread, bool withChurch)
        {
            var rng = new Rng(Fnv1a(id));
            var hf = Region.Hf;
            var c2 = SimMath.XZ(center);
            if (withChurch) BuildChurch(id, c2);
            var placed = new List<Vector2>();
            int tries = 0, built = 0;
            while (built < count && tries < 900)
            {
                tries++;
                float r = MathF.Sqrt(rng.Randf()) * spread + 25f;
                float a = rng.Randf() * 2f * MathF.PI;
                var q = c2 + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
                var g = hf.Gradient(q.X, q.Y);
                if (g.Length() > MaxHouseGradient || hf.HeightAt(q.X, q.Y) < Region.LakeLevel + 2f) continue;
                if (_trails.DistanceToTrail(q.X, q.Y) < 9f) continue;
                bool free = true;
                foreach (var o in placed)
                    if (Vector2.Distance(o, q) < HouseSpacing) { free = false; break; }
                if (!free) continue;
                float yaw = g.Length() > 0.02f ? MathF.Atan2(g.X, g.Y) : rng.Randf() * 2f * MathF.PI;
                float s = rng.RandfRange(0.8f, 1.3f);
                float sy = rng.RandfRange(0.95f, 1.1f);
                var half = new Vector2(5.7f * s, 7.45f * s);
                var foot = Foot.Rect(q, yaw, half);
                // Emprise réelle (toit et balcon compris) : à l'écart des sentiers et des zones libres.
                if (_trailIndex.Distance(foot, 30f) < BuildingTrailClearance || !_reserved.Free(foot, 1f, false)) continue;
                // Pied du chalet au point le plus bas de son emprise : jamais de vide dessous.
                float lo = hf.HeightAt(q.X, q.Y);
                bool wet = false;
                for (int k = 0; k < 4; k++)
                {
                    var cq = foot.Corner(k);
                    float hc = hf.HeightAt(cq.X, cq.Y);
                    lo = MathF.Min(lo, hc);
                    wet |= hc < Region.LakeLevel + 0.5f;
                }
                if (wet) continue;
                placed.Add(q);
                var pos = new Vector3(q.X, lo - 0.3f, q.Y);
                string bid = "house:" + id + ":" + built;
                Buildings.Add(new Building
                {
                    Id = bid, Group = id, Kind = BuildingKind.Chalet, Pos = pos, Yaw = yaw, Scale = new Vector3(s, sy, s),
                    Variant = built % 3, HalfFootprint = half, Height = 10.85f * sy,
                });
                AddChaletShapes(Obstacles.AddOwner(bid), pos, yaw, s, sy);
                _reserved.Add(foot);
                if (built < 3) Chimneys.Add(new Local(pos, yaw).P(2.2f * s, 10.9f * sy, 3.0f * s));
                built++;
            }
        }

        /// Église : nef 9 × 8 × 20 m, clocher 5 × 20 × 5 m, flèche (pyramide → cône).
        /// Godot : au centre + (−30, −20) ; si la place est prise (sentier), on
        /// cherche autour en spirale.
        void BuildChurch(string id, Vector2 center)
        {
            var half = new Vector2(4.5f, 11.75f);
            var baseOff = new Vector2(-30f, -20f);
            for (int k = 0; k < 64; k++)
            {
                float ang = k * 2.39996f;   // angle d'or : spirale régulière
                var c = center + baseOff + (k == 0 ? Vector2.Zero : new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * (6f * MathF.Sqrt(k)));
                // Le clocher est en −z : l'emprise est centrée 1,75 m vers −z.
                var fc = c + new Vector2(0, -1.75f);
                var foot = Foot.Rect(fc, 0f, half);
                if (_trailIndex.Distance(foot, 30f) < BuildingTrailClearance || !_reserved.Free(foot, 1f, false)) continue;
                float lo = float.MaxValue;
                for (int j = 0; j < 4; j++)
                {
                    var q = foot.Corner(j);
                    lo = MathF.Min(lo, Region.Hf.HeightAt(q.X, q.Y));
                }
                if (lo < Region.LakeLevel + 1f) continue;
                var pos = new Vector3(c.X, lo - 0.5f, c.Y);
                string bid = "church:" + id;
                Buildings.Add(new Building
                {
                    Id = bid, Group = id, Kind = BuildingKind.Church, Pos = pos, HalfFootprint = half, Height = 29f,
                });
                int o = Obstacles.AddOwner(bid);
                Obstacles.AddBox(o, ObstacleKind.Building, pos + new Vector3(0, 4f, 0), 0f, new Vector3(4.5f, 4f, 10f));
                Obstacles.AddBox(o, ObstacleKind.Building, pos + new Vector3(0, 10f, -11f), 0f, new Vector3(2.5f, 10f, 2.5f));
                // Flèche à 4 pans (rayon 3,6 aux arêtes, 2,55 aux faces) : cône de rayon 3.
                Obstacles.AddFrustum(o, ObstacleKind.Building, pos + new Vector3(0, 0, -11f), 3f, 20f, 0f, 29f);
                _reserved.Add(foot);
                return;
            }
        }

        /// Formes d'un chalet (landmarks.gd chalet_mesh), à l'échelle (s, sy, s) :
        /// murs (rez en pierre + étage bois), toit à deux pans (prisme triangulaire,
        /// débords compris), balcon en façade (−z) et cheminée.
        void AddChaletShapes(int o, Vector3 pos, float yaw, float s, float sy)
        {
            var L = new Local(pos, yaw);
            Obstacles.AddBox(o, ObstacleKind.Building, L.P(0, 2.85f * sy, 0), yaw, new Vector3(4.6f * s, 3.35f * sy, 6.1f * s));
            Obstacles.AddPrism(o, ObstacleKind.Building, pos, yaw,
                new[] { new Vector2(-5.65f * s, 6.1f * sy), new Vector2(5.65f * s, 6.1f * sy), new Vector2(0f, 9.95f * sy) }, 6.9f * s);
            Obstacles.AddBox(o, ObstacleKind.Building, L.P(0, 3.8f * sy, -6.7f * s), yaw, new Vector3(4.2f * s, 0.55f * sy, 0.7f * s));
            Obstacles.AddBox(o, ObstacleKind.Building, L.P(2.2f * s, 9.65f * sy, 3.0f * s), yaw, new Vector3(0.4f * s, 1.2f * sy, 0.4f * s));
        }

        /// Fontaine du hameau (bassin Ø 2,2 m, 0,7 m de haut) ; la gourde est posée
        /// à 1,6 m du centre (comme game.gd). Déplacée si le centre est sur un sentier.
        void BuildFountain(Hamlet h)
        {
            var c = SimMath.XZ(h.Pos);
            for (int k = 0; k < 64; k++)
            {
                float ang = k * 2.39996f;
                var q = c + (k == 0 ? Vector2.Zero : new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * (2f * MathF.Sqrt(k)));
                var f = Foot.Circle(q, 2.4f);
                if (_trailIndex.Distance(f, 10f) < TrailClearance || !_reserved.Free(f, 0f, false)) continue;
                c = q;
                break;
            }
            var pos = Ground(c);
            string id = "fountain:" + h.Id;
            Buildings.Add(new Building
            {
                Id = id, Group = h.Id, Kind = BuildingKind.Fountain, Pos = pos, HalfFootprint = new Vector2(1.1f, 1.1f), Height = 0.55f,
            });
            Obstacles.AddFrustum(Obstacles.AddOwner(id), ObstacleKind.Other, pos, 1.1f, -0.15f, 1.0f, 0.55f);
            FountainItems[h.Id] = Ground(c + new Vector2(1.6f, 0f));
            _reserved.Add(Foot.Circle(c, 2.4f));
        }

        /// Place et bancs d'un hameau (v26) : un disque de pavés au pied de la fontaine (rayon 4,5 m) et deux bancs
        /// face à la place. Décor sans collision (un banc est plus bas que le corps) : on évite seulement les sentiers.
        void BuildHamletDecor(Hamlet h)
        {
            Building fountain = Buildings.Find(b => b.Id == "fountain:" + h.Id);
            if (fountain == null) return;
            var c = SimMath.XZ(fountain.Pos);
            Props.Add(new Prop { Id = "plaza:" + h.Id, Kind = PropKind.Plaza, Pos = fountain.Pos, Ref = h.Id });
            _reserved.Add(Foot.Circle(c, 4.5f));
            int k = 0;
            foreach (float deg in new[] { 60f, 240f })
            {
                var at = PlaceSmall(c, Rot(new Vector2(0f, 4.5f), deg * MathF.PI / 180f), 0.1f);
                var pos = Ground(at);
                // Dossier côté extérieur (+z local vers l'extérieur) : on s'assoit face au centre de la place.
                float yaw = YawOf(SimMath.SafeNormalize(at - c));
                Props.Add(new Prop { Id = "bench:" + h.Id + ":" + k++, Kind = PropKind.Bench, Pos = pos, Yaw = yaw, Ref = h.Id });
                _reserved.Add(Foot.Circle(at, 0.8f));
            }
        }

        // =============================================================== petits objets

        /// Arrêt de navette (landmarks.gd add_bus_stop) : poteau + panneau jaune.
        /// L'arrêt (point où l'on monte) reste libre : le poteau est planté 2 m plus
        /// loin du chemin.
        void BuildBusStop(ShuttleStop s)
        {
            var q = _trails.NodePosition(_trails.NearestNode(s.Pos));
            var away = SimMath.SafeNormalize(new Vector2(s.Pos.X - q.X, s.Pos.Z - q.Z));
            if (away == Vector2.Zero) away = new Vector2(1, 0);
            var pole = PlaceSmall(SimMath.XZ(s.Pos), away * 2f, 0.1f);
            var pos = Ground(pole);
            float yaw = YawOf(away);
            Props.Add(new Prop { Id = "busstop:" + s.Id, Kind = PropKind.BusStop, Pos = pos, Yaw = yaw, Ref = s.Name });
            int o = Obstacles.AddOwner("busstop:" + s.Id);
            Obstacles.AddCylinder(o, ObstacleKind.Other, pos, 0.05f, -0.2f, 2.6f);
            Obstacles.AddBox(o, ObstacleKind.Other, pos + new Vector3(0, 2.5f, 0), yaw + MathF.PI / 2f, new Vector3(0.45f, 0.3f, 0.025f));
            _reserved.Add(Foot.Circle(pole, 0.6f));
        }

        /// v33 (lot V33-SOMMETS, révisé) : parking de départ de sentier, au bout de la route ou de la piste du défi sommet.
        /// Dalle de gravier 12 m × 7 m dont les coins suivent le relief (aucune collision), panneau de départ (poteau) au bord
        /// du chemin. L'aire est réservée (pas d'arbre). Le long axe est parallèle au chemin le plus proche.
        void BuildParking(SummitChallenge c)
        {
            var centre = new Vector2(c.StartX, c.StartZ);
            var toward = SimMath.SafeNormalize(NearestOtherTrailPoint(centre) - centre);
            if (toward == Vector2.Zero) toward = new Vector2(0f, 1f);
            // Long axe : l'orientation la plus plate de la dalle (12 directions), sans terrassement.
            var along = new Vector2(1f, 0f);
            float best = float.MaxValue;
            for (int k = 0; k < 12; k++)
            {
                float a = k * MathF.PI / 12f;
                var d = new Vector2(MathF.Cos(a), MathF.Sin(a));
                float range = PadRange(centre, d);
                if (range < best) { best = range; along = d; }
            }
            var side = new Vector2(-along.Y, along.X);
            var corners = new Vector3[4];
            var offs = new[] { new Vector2(-6f, -3.5f), new Vector2(6f, -3.5f), new Vector2(6f, 3.5f), new Vector2(-6f, 3.5f) };
            for (int i = 0; i < 4; i++)
            {
                var p = centre + along * offs[i].X + side * offs[i].Y;
                corners[i] = new Vector3(p.X, Region.Hf.HeightAt(p.X, p.Y) + 0.04f, p.Y);
            }
            Props.Add(new Prop { Id = "parking:" + c.Start, Kind = PropKind.Parking, Pos = Ground(centre), Yaw = YawOf(along), Ref = c.StartName, Corners = corners });
            var sign = centre + toward * 5.5f;
            Props.Add(new Prop { Id = "depart:" + c.Start, Kind = PropKind.Signpost, Pos = Ground(sign), Yaw = YawOf(toward), Ref = c.StartName });
            _reserved.Add(Foot.Circle(centre, 9f));
            _reserved.Add(Foot.Circle(sign, 1f));
        }

        /// <summary>Dénivelé (m) d'une dalle 12 m × 7 m centrée en `c`, long axe `d` (unitaire).</summary>
        float PadRange(Vector2 c, Vector2 d)
        {
            var n = new Vector2(-d.Y, d.X);
            float mn = float.MaxValue, mx = float.MinValue;
            for (float u = -6f; u <= 6f; u += 1f)
                for (float v = -3.5f; v <= 3.5f; v += 1f)
                {
                    var p = c + d * u + n * v;
                    float h = Region.Hf.HeightAt(p.X, p.Y);
                    mn = MathF.Min(mn, h); mx = MathF.Max(mx, h);
                }
            return mx - mn;
        }

        /// <summary>Point du tracé le plus proche de `c` qui n'est pas `c` lui-même (un parking est au bout de sa piste).</summary>
        Vector2 NearestOtherTrailPoint(Vector2 c)
        {
            var best = c; float bd = float.MaxValue;
            foreach (var t in Region.Trails)
                foreach (var q in t.Points)
                {
                    float d = Vector2.Distance(q, c);
                    if (d > 3f && d < bd) { bd = d; best = q; }
                }
            return best;
        }

        /// Manches à air (décollages : 15 m vers l'aval ; atterrissages : en bord de
        /// terrain, plus au centre où arrivent les sentiers) et croix des sommets
        /// (au point le plus haut libre près du sommet, l'arrivée du sentier restant libre).
        void BuildPoiProps()
        {
            foreach (var p in Region.Pois)
            {
                var c = new Vector2(p.X, p.Z);
                switch (p.Type)
                {
                    case "takeoff":
                    {
                        float h = p.HeadingDeg * SimMath.Deg2Rad;
                        var down = new Vector2(MathF.Sin(h), -MathF.Cos(h));
                        // Sur le côté de l'aire d'envol (Godot : dans l'axe, gênant pour courir).
                        var at = PlaceSmall(c, down * 15f + new Vector2(-down.Y, down.X) * 16f, 0.1f);
                        AddWindsock(p, at);
                        break;
                    }
                    case "landing":
                    {
                        float rad = MathF.Max(p.Radius, 50f) + 3f;
                        AddWindsock(p, PlaceSmall(c, new Vector2(rad, 0f), 0.1f));
                        break;
                    }
                    case "summit":
                    {
                        Vector2 best = c;
                        float bestH = float.NegativeInfinity;
                        foreach (float r in new[] { 3f, 5f, 8f, 12f })
                            for (int k = 0; k < 8; k++)
                            {
                                var q = c + Rot(new Vector2(0, r), k * MathF.PI / 4f);
                                if (_trailIndex.Distance(Foot.Circle(q, 1.1f), 10f) < TrailClearance) continue;
                                float hq = Region.Hf.HeightAt(q.X, q.Y);
                                if (hq > bestH) { bestH = hq; best = q; }
                            }
                        var pos = Ground(best);
                        string id = "cross:" + p.Id;
                        Props.Add(new Prop { Id = id, Kind = PropKind.SummitCross, Pos = pos, Ref = p.Id });
                        int o = Obstacles.AddOwner(id);
                        Obstacles.AddBox(o, ObstacleKind.Other, pos + new Vector3(0, 1.75f, 0), 0f, new Vector3(0.125f, 2.25f, 0.125f));
                        Obstacles.AddBox(o, ObstacleKind.Other, pos + new Vector3(0, 3f, 0), 0f, new Vector3(1f, 0.125f, 0.125f));
                        _reserved.Add(Foot.Circle(best, 1.1f));
                        break;
                    }
                }
            }
        }

        void AddWindsock(Poi p, Vector2 at)
        {
            var pos = Ground(at);
            string id = "windsock:" + p.Id;
            Props.Add(new Prop { Id = id, Kind = PropKind.Windsock, Pos = pos, Yaw = -p.HeadingDeg * SimMath.Deg2Rad, Ref = p.Id });
            // Seul le mât est un obstacle : la manche tourne avec le vent (rendu).
            Obstacles.AddCylinder(Obstacles.AddOwner(id), ObstacleKind.Other, pos, 0.07f, -0.2f, 6f);
            _reserved.Add(Foot.Circle(at, 0.5f));
        }

        /// Poteaux indicateurs (trails_view.gd) : un par lieu de départ / d'arrivée,
        /// à (4 ; 4,5) m du point (≈ 6 m), tourné autour du lieu s'il gêne un sentier.
        void BuildSignposts()
        {
            var ids = new List<string>();
            foreach (var t in Region.Trails)
                foreach (var id in new[] { t.From, t.To })
                    if (!ids.Contains(id)) ids.Add(id);
            foreach (var pid in ids)
            {
                var p = Region.Poi(pid);
                if (p == null) continue;
                var at = PlaceSmall(new Vector2(p.X, p.Z), new Vector2(4f, 4.5f), 0.1f);
                var pos = Ground(at);
                string id = "sign:" + pid;
                Props.Add(new Prop { Id = id, Kind = PropKind.Signpost, Pos = pos, Ref = pid });
                Obstacles.AddCylinder(Obstacles.AddOwner(id), ObstacleKind.Other, pos, 0.07f, -0.2f, 2.8f);
                _reserved.Add(Foot.Circle(at, 0.5f));
            }
        }

        /// v27 : vrai si `p` est à moins de `r` m d'un coude du tracé `pts` (sommet où le cap tourne de plus de 20°).
        static bool NearBend(Vector2[] pts, Vector2 p, float r)
        {
            for (int i = 1; i + 1 < pts.Length; i++)
            {
                if (Vector2.Distance(p, pts[i]) >= r) continue;
                var u = SimMath.SafeNormalize(pts[i] - pts[i - 1]);
                var v = SimMath.SafeNormalize(pts[i + 1] - pts[i]);
                if (Vector2.Dot(u, v) < MathF.Cos(20f * MathF.PI / 180f)) return true;
            }
            return false;
        }

        /// Balises (piquets rouge et blanc) tous les 150 m, à 3 m du bord gauche du sentier (v27 ; 1,3 m avant),
        /// jamais dans un coude ; sautées si elles gênent un autre sentier.
        void BuildWaymarks()
        {
            int n = 0;
            foreach (var t in Region.Trails)
            {
                var pts = Densify(t.Points, 4f);
                float since = WaymarkEvery * 0.5f;
                for (int k = 0; k < pts.Count; k++)
                {
                    var p = pts[k];
                    if (k > 0) since += Vector2.Distance(p, pts[k - 1]);
                    if (since < WaymarkEvery) continue;
                    var a = pts[Math.Max(k - 1, 0)];
                    var b = pts[Math.Min(k + 1, pts.Count - 1)];
                    var tangent = SimMath.SafeNormalize(b - a);
                    var side = new Vector2(-tangent.Y, tangent.X);
                    var q = p + side * WaymarkTrailM;
                    // v27 : pas dans un coude, et piquet à au moins WaymarkTrailM de tout sentier (Foot.Circle : rayon du piquet).
                    if (NearBend(t.Points, p, WaymarkBendM)) continue;
                    if (_trailIndex.Distance(Foot.Circle(q, 0.08f), WaymarkTrailM + 3f) < WaymarkTrailM - 0.08f) continue;
                    since = 0f;
                    var pos = Ground(q);
                    float yaw = MathF.Atan2(tangent.X, tangent.Y);
                    string id = "waymark:" + t.Id + ":" + n++;
                    Props.Add(new Prop { Id = id, Kind = PropKind.Waymark, Pos = pos, Yaw = yaw, Ref = t.Id });
                    Obstacles.AddBox(Obstacles.AddOwner(id), ObstacleKind.Fence, pos + new Vector3(0, 0.5f, 0), yaw, new Vector3(0.05f, 0.7f, 0.05f));
                    _reserved.Add(Foot.Circle(q, 0.3f));
                }
            }
        }

        /// Point libre près de c + offset : on tourne l'offset autour de c (pas de 30°),
        /// puis on l'allonge, jusqu'à être à TrailClearance de tout sentier et hors
        /// des bâtiments.
        Vector2 PlaceSmall(Vector2 c, Vector2 offset, float radius)
        {
            for (int ring = 0; ring < 4; ring++)
                for (int k = 0; k < 12; k++)
                {
                    var q = c + Rot(offset * (1f + 0.5f * ring), k * MathF.PI / 6f);
                    var f = Foot.Circle(q, radius);
                    if (_trailIndex.Distance(f, 10f) >= TrailClearance && _reserved.Free(f, 0.3f, true)) return q;
                }
            return c + offset;
        }

        // =============================================================== forêt

        /// Exclusions d'un arbre (évaluées une fois, à la génération de sa cellule) : rien sur un
        /// sentier (le tronc, ou la couronne si elle descend à hauteur d'homme), rien sous une
        /// couronne qui touche un bâtiment, une aire d'envol, une gare, un quai…
        public const float TreeCrownClearance = HeadRoom + 1.5f;

        bool AcceptTree(TreeInstance t)
        {
            var c = new Vector2(t.Pos.X, t.Pos.Z);
            foreach (var (cc, cr) in _clearings)
                if (Vector2.Distance(c, cc) < cr + t.CrownRadius) return false;
            foreach (var (sa, sb, sw) in _strips)
                if (SegmentDistance(c, sa, sb) < sw + t.CrownRadius) return false;
            // Couronne basse (le sol autour du tronc peut être plus bas que le sentier) : c'est
            // la couronne entière qui doit rester à 2 m du sentier (v27, coudes compris), pas seulement le tronc.
            // « Basse » se mesure au sol du SENTIER, pas au pied de l'arbre : sur une pente, le sentier peut être
            // plus haut que le pied (v26 : un épicéa de couronne à 3,8 m au pied tenait à 1,4 m du corps sur le
            // sentier du Cross). On majore donc la montée du terrain sur la distance couronne + sentier.
            float rise = Region.Hf.Gradient(c.X, c.Y).Length() * (t.CrownRadius + TreeTrailClearance + 1f);
            float footR = t.CrownBase < TreeCrownClearance + rise ? t.CrownRadius : t.TrunkRadius;
            if (_trailIndex.Distance(Foot.Circle(c, footR), TreeTrailClearance + 1f) < TreeTrailClearance) return false;
            return _reserved.Free(Foot.Circle(c, t.CrownRadius), 0.5f, false);
        }

        // =============================================================== cailloux

        /// Cailloux de ground_detail.gd (régénérés autour de la caméra, case de 1,6 m) :
        /// fonction pure de la case, pour que le rendu les retrouve partout. Ils
        /// dépassent du sol de 0,1 × échelle au plus (≤ 0,27 m) : on les enjambe, ce
        /// ne sont donc PAS des obstacles.
        public static bool GroundRock(RegionData region, int i, int j, out RockInstance rock)
        {
            rock = default;
            uint h = Hash2(i, j);
            float x = (i + (h % 1000) / 1000f) * RockCell;
            float z = (j + ((h / 1000) % 1000) / 1000f) * RockCell;
            if (!region.Hf.Contains(x, z, 2f)) return false;
            float y = region.Hf.HeightAt(x, z);
            if (y < region.LakeLevel + 0.5f) return false;
            float slope = region.Hf.Gradient(x, z).Length();
            float roll = ((h / 1000000) % 100) / 100f;
            if (!((slope > 0.45f || y > 2300f) && roll < 0.12f)) return false;
            float s = 0.15f + roll * 2.5f;
            rock = new RockInstance { Pos = new Vector3(x, y - s * 0.2f, z), Scale = s, Yaw = roll * 20f };
            return true;
        }

        static uint Hash2(int i, int j)
        {
            unchecked
            {
                uint h = (uint)i * 0x8da6b343u ^ (uint)j * 0xd8163841u;
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                h ^= h >> 16;
                return h;
            }
        }

        // =============================================================== outils

        Vector3 Ground(Vector2 xz) => new Vector3(xz.X, Region.Hf.HeightAt(xz.X, xz.Y), xz.Y);

        /// Cap tel que +z local → (sin yaw, cos yaw) = dir.
        static float YawOf(Vector2 dir) => MathF.Atan2(dir.X, dir.Y);

        /// Rotation (x, z) d'un vecteur local par `yaw` (même convention que les bâtiments).
        static Vector2 Rot(Vector2 l, float yaw)
        {
            float c = MathF.Cos(yaw), s = MathF.Sin(yaw);
            return new Vector2(l.X * c + l.Y * s, -l.X * s + l.Y * c);
        }

        static List<Vector2> Densify(Vector2[] src, float step)
        {
            var o = new List<Vector2>();
            for (int k = 0; k < src.Length - 1; k++)
            {
                var a = src[k];
                var b = src[k + 1];
                int n = Math.Max((int)MathF.Ceiling(Vector2.Distance(a, b) / step), 1);
                for (int i = 0; i < n; i++) o.Add(Vector2.Lerp(a, b, (float)i / n));
            }
            if (src.Length > 0) o.Add(src[src.Length - 1]);
            return o;
        }

        /// FNV-1a 64 bits : graine stable tirée d'un identifiant (Godot : hash(id)).
        public static ulong Fnv1a(string s)
        {
            ulong h = 14695981039346656037UL;
            foreach (char ch in s)
            {
                h ^= ch;
                h *= 1099511628211UL;
            }
            return h;
        }

        /// Repère local d'un objet (origine + cap).
        readonly struct Local
        {
            readonly Vector3 _o;
            readonly float _c, _s;
            public Local(Vector3 o, float yaw) { _o = o; _c = MathF.Cos(yaw); _s = MathF.Sin(yaw); }
            public Vector3 P(float x, float y, float z) => _o + new Vector3(x * _c + z * _s, y, -x * _s + z * _c);
        }
    }

    // ===================================================================== emprises 2D

    /// <summary>Emprise au sol : rectangle tourné (demi-dimensions H) arrondi de Round
    /// (cercle : H = 0). Sert à la disposition (chevauchements, distance aux sentiers).</summary>
    public readonly struct Foot
    {
        public readonly Vector2 C, H;
        public readonly float Cos, Sin, Round;

        Foot(Vector2 c, float yaw, Vector2 h, float round)
        {
            C = c; H = h; Round = round;
            Cos = MathF.Cos(yaw); Sin = MathF.Sin(yaw);
        }

        public static Foot Rect(Vector2 c, float yaw, Vector2 half) => new Foot(c, yaw, half, 0f);
        public static Foot Circle(Vector2 c, float r) => new Foot(c, 0f, Vector2.Zero, r);

        public float Extent => H.Length() + Round;

        Vector2 ToLocal(Vector2 p)
        {
            var d = p - C;
            return new Vector2(d.X * Cos - d.Y * Sin, d.X * Sin + d.Y * Cos);
        }

        /// <summary>Coin k (0..3) du rectangle, en coordonnées monde.</summary>
        public Vector2 Corner(int k)
        {
            float lx = (k == 0 || k == 3) ? -H.X : H.X;
            float lz = k < 2 ? -H.Y : H.Y;
            return C + new Vector2(lx * Cos + lz * Sin, -lx * Sin + lz * Cos);
        }

        /// <summary>Distance d'un point au rectangle (sans l'arrondi).</summary>
        public float RectDistance(Vector2 p)
        {
            var l = ToLocal(p);
            float dx = MathF.Max(MathF.Abs(l.X) - H.X, 0f), dz = MathF.Max(MathF.Abs(l.Y) - H.Y, 0f);
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Distance d'un segment à l'emprise (0 si contact).</summary>
        public float SegmentDistance(Vector2 a, Vector2 b)
        {
            var la = ToLocal(a);
            var lb = ToLocal(b);
            float d;
            if (H == Vector2.Zero)
                d = Vector2.Distance(Vector2.Zero, TrailNetwork.ClosestPointToSegment(Vector2.Zero, la, lb));
            else if (SegmentHitsBox(la, lb, H))
                d = 0f;
            else
            {
                d = MathF.Min(BoxDist(la, H), BoxDist(lb, H));
                for (int k = 0; k < 4; k++)
                {
                    var c = new Vector2((k == 0 || k == 3) ? -H.X : H.X, k < 2 ? -H.Y : H.Y);
                    d = MathF.Min(d, Vector2.Distance(c, TrailNetwork.ClosestPointToSegment(c, la, lb)));
                }
            }
            return MathF.Max(d - Round, 0f);
        }

        /// <summary>Distance entre deux emprises (0 si chevauchement).</summary>
        public static float Distance(in Foot a, in Foot b)
        {
            float d;
            if (a.H == Vector2.Zero) d = b.RectDistance(a.C);
            else if (b.H == Vector2.Zero) d = a.RectDistance(b.C);
            else if (RectsOverlap(a, b)) d = 0f;
            else
            {
                d = float.PositiveInfinity;
                for (int k = 0; k < 4; k++)
                {
                    d = MathF.Min(d, b.RectDistance(a.Corner(k)));
                    d = MathF.Min(d, a.RectDistance(b.Corner(k)));
                }
            }
            return MathF.Max(d - a.Round - b.Round, 0f);
        }

        static float BoxDist(Vector2 p, Vector2 h)
        {
            float dx = MathF.Max(MathF.Abs(p.X) - h.X, 0f), dz = MathF.Max(MathF.Abs(p.Y) - h.Y, 0f);
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        /// Segment / boîte alignée (découpage de Liang-Barsky).
        static bool SegmentHitsBox(Vector2 a, Vector2 b, Vector2 h)
        {
            float t0 = 0f, t1 = 1f;
            var d = b - a;
            for (int ax = 0; ax < 2; ax++)
            {
                float p = ax == 0 ? a.X : a.Y, dd = ax == 0 ? d.X : d.Y, e = ax == 0 ? h.X : h.Y;
                if (MathF.Abs(dd) < 1e-9f)
                {
                    if (p < -e || p > e) return false;
                    continue;
                }
                float u0 = (-e - p) / dd, u1 = (e - p) / dd;
                if (u0 > u1) (u0, u1) = (u1, u0);
                t0 = MathF.Max(t0, u0);
                t1 = MathF.Min(t1, u1);
                if (t0 > t1) return false;
            }
            return true;
        }

        /// Théorème des axes séparateurs (4 axes pour deux rectangles).
        static bool RectsOverlap(in Foot a, in Foot b)
        {
            var axes = new[] { new Vector2(a.Cos, -a.Sin), new Vector2(a.Sin, a.Cos), new Vector2(b.Cos, -b.Sin), new Vector2(b.Sin, b.Cos) };
            for (int k = 0; k < 4; k++)
            {
                var n = axes[k];
                float ra = a.H.X * MathF.Abs(Vector2.Dot(n, axes[0])) + a.H.Y * MathF.Abs(Vector2.Dot(n, axes[1]));
                float rb = b.H.X * MathF.Abs(Vector2.Dot(n, axes[2])) + b.H.Y * MathF.Abs(Vector2.Dot(n, axes[3]));
                if (MathF.Abs(Vector2.Dot(n, b.C - a.C)) > ra + rb) return false;
            }
            return true;
        }
    }

    /// Grille d'emprises réservées (disposition uniquement).
    sealed class FootGrid
    {
        readonly float _cell;
        readonly List<Foot> _feet = new List<Foot>();
        readonly Dictionary<(int, int), List<int>> _grid = new Dictionary<(int, int), List<int>>();

        public FootGrid(float cell) { _cell = cell; }

        public void Add(in Foot f)
        {
            int id = _feet.Count;
            _feet.Add(f);
            float e = f.Extent;
            for (int i = Key(f.C.X - e); i <= Key(f.C.X + e); i++)
                for (int j = Key(f.C.Y - e); j <= Key(f.C.Y + e); j++)
                {
                    if (!_grid.TryGetValue((i, j), out var l)) { l = new List<int>(); _grid[(i, j)] = l; }
                    l.Add(id);
                }
        }

        int Key(float v) => (int)MathF.Floor(v / _cell);

        /// Libre si aucune emprise réservée n'est à moins de `margin`.
        /// rectsOnly : seuls comptent les rectangles (bâtiments, quais, aires d'envol) —
        /// pour les petits poteaux, qui peuvent se planter dans une zone circulaire.
        public bool Free(in Foot f, float margin, bool rectsOnly)
        {
            float e = f.Extent + margin;
            for (int i = Key(f.C.X - e); i <= Key(f.C.X + e); i++)
                for (int j = Key(f.C.Y - e); j <= Key(f.C.Y + e); j++)
                {
                    if (!_grid.TryGetValue((i, j), out var l)) continue;
                    foreach (int id in l)
                    {
                        var g = _feet[id];
                        if (rectsOnly && g.H == Vector2.Zero) continue;
                        if (Vector2.Distance(g.C, f.C) > g.Extent + e) continue;
                        // ≤ : avec une marge nulle, deux emprises qui se chevauchent (distance 0) sont refusées.
                        if (Foot.Distance(f, g) <= margin) return false;
                    }
                }
            return true;
        }
    }

    /// Segments de sentiers (points bruts de la région) rangés par case de 32 m.
    sealed class TrailIndex
    {
        const float Cell = 32f;
        readonly List<(Vector2 A, Vector2 B)> _segs = new List<(Vector2, Vector2)>();
        readonly Dictionary<(int, int), List<int>> _grid = new Dictionary<(int, int), List<int>>();
        readonly HashSet<int> _seen = new HashSet<int>();

        public TrailIndex(RegionData region)
        {
            foreach (var t in region.Trails)
                for (int k = 0; k + 1 < t.Points.Length; k++) Add(t.Points[k], t.Points[k + 1]);
        }

        public void Add(Vector2 a, Vector2 b)
        {
            int id = _segs.Count;
            _segs.Add((a, b));
            for (int i = Key(MathF.Min(a.X, b.X)); i <= Key(MathF.Max(a.X, b.X)); i++)
                for (int j = Key(MathF.Min(a.Y, b.Y)); j <= Key(MathF.Max(a.Y, b.Y)); j++)
                {
                    if (!_grid.TryGetValue((i, j), out var l)) { l = new List<int>(); _grid[(i, j)] = l; }
                    l.Add(id);
                }
        }

        static int Key(float v) => (int)MathF.Floor(v / Cell);

        /// Distance de l'emprise au sentier le plus proche, cherchée jusqu'à `range` m
        /// au-delà de l'emprise (au-delà : +∞).
        public float Distance(in Foot f, float range)
        {
            float e = f.Extent + range;
            float best = float.PositiveInfinity;
            _seen.Clear();
            for (int i = Key(f.C.X - e); i <= Key(f.C.X + e); i++)
                for (int j = Key(f.C.Y - e); j <= Key(f.C.Y + e); j++)
                {
                    if (!_grid.TryGetValue((i, j), out var l)) continue;
                    foreach (int id in l)
                    {
                        if (!_seen.Add(id)) continue;
                        var s = _segs[id];
                        best = MathF.Min(best, f.SegmentDistance(s.A, s.B));
                        if (best <= 0f) return 0f;
                    }
                }
            return best;
        }
    }
}
