using System;
using System.Collections.Generic;
using System.Numerics;

// « Navette des pilotes » : comme dans les vrais sites de vol libre, un
// minibus relie villages, hameaux et atterrissages (et ramène les pilotes
// posés à l'atterrissage). Il roule sur les chemins (le réseau de sentiers),
// vitesse réelle (≈ 50 km/h) ; le temps du trajet peut être accéléré par le joueur. Prix : 2 pièces.
namespace ChMickair.Sim
{
    /// <summary>Gabarit et suspension du minibus (partagés par la simulation et l'affichage).
    /// Les roues sont liées à la caisse par des moyeux : leur débattement est limité à ±Travel autour de
    /// la position de repos. La caisse suit le plan des quatre points de contact des roues ; si le relief
    /// ne peut pas être suivi (roue hors débattement, dessous de caisse dans un talus), le minibus ralentit.</summary>
    public static class MinibusBody
    {
        /// <summary>Position des essieux (m) : voie ±AxleX, empattement ±AxleZ ; +z = avant.</summary>
        public const float AxleX = 0.82f, AxleZ = 1.55f;
        /// <summary>Rayon de roue (m) et altitude du dessous de caisse au-dessus du plan des contacts (m).</summary>
        public const float WheelR = 0.36f, BodyBottom = 0.55f;
        /// <summary>Débattement de la suspension (m) : ±15 cm autour de la position de repos.</summary>
        public const float Travel = 0.15f;
        /// <summary>Écart (m) entre une roue et le plan de caisse qu'on suit sans ralentir.</summary>
        public const float FreeResidual = 0.10f;
        /// <summary>Tolérance (m) de dessous de caisse au-dessus d'un talus avant de ralentir.</summary>
        public const float FreeUnderBody = 0.02f;
        /// <summary>Positions des roues : avant gauche, avant droite, arrière gauche, arrière droite.</summary>
        public static readonly float[] WheelX = { -AxleX, AxleX, -AxleX, AxleX };
        public static readonly float[] WheelZ = { AxleZ, AxleZ, -AxleZ, -AxleZ };

        /// <summary>Facteur de vitesse (0..1) selon le relief sous le minibus, centré en `c` (x, z), cap `fwd` (unitaire).
        /// Plan des roues par moindres carrés (exact pour quatre points) ; résidus des roues et dessous de caisse.</summary>
        public static float RoughnessFactor(Heightfield hf, Vector2 c, Vector2 fwd)
        {
            var right = new Vector2(-fwd.Y, fwd.X);
            float g0 = Wheel(hf, c, fwd, right, 0), g1 = Wheel(hf, c, fwd, right, 1);
            float g2 = Wheel(hf, c, fwd, right, 2), g3 = Wheel(hf, c, fwd, right, 3);
            float h0 = (g0 + g1 + g2 + g3) * 0.25f;
            float sz = ((g0 + g1) - (g2 + g3)) * 0.5f / (2f * AxleZ);
            float sx = ((g1 + g3) - (g0 + g2)) * 0.5f / (2f * AxleX);
            float worstWheel = 0f;
            worstWheel = MathF.Max(worstWheel, MathF.Abs(g0 - (h0 + sz * WheelZ[0] + sx * WheelX[0])));
            worstWheel = MathF.Max(worstWheel, MathF.Abs(g1 - (h0 + sz * WheelZ[1] + sx * WheelX[1])));
            worstWheel = MathF.Max(worstWheel, MathF.Abs(g2 - (h0 + sz * WheelZ[2] + sx * WheelX[2])));
            worstWheel = MathF.Max(worstWheel, MathF.Abs(g3 - (h0 + sz * WheelZ[3] + sx * WheelX[3])));
            // Dessous de caisse : le relief ne doit pas dépasser le plan de la caisse (grille du dessous).
            float worstBody = 0f;
            foreach (float lx in new[] { -0.85f, 0f, 0.85f })
                for (int k = -4; k <= 4; k++)
                {
                    float lz = k * 0.55f;
                    float plane = h0 + sz * lz + sx * lx + BodyBottom;
                    float ground = hf.HeightAt(c.X + fwd.X * lz + right.X * lx, c.Y + fwd.Y * lz + right.Y * lx);
                    worstBody = MathF.Max(worstBody, ground - plane);
                }
            float f = 1f;
            if (worstWheel > FreeResidual) f = MathF.Min(f, FreeResidual / worstWheel);
            if (worstBody > FreeUnderBody) f = MathF.Min(f, 0.02f / (worstBody - FreeUnderBody + 0.02f));
            return Math.Clamp(f, 0.15f, 1f);
        }

        static float Wheel(Heightfield hf, Vector2 c, Vector2 fwd, Vector2 right, int i)
            => hf.HeightAt(c.X + fwd.X * WheelZ[i] + right.X * WheelX[i], c.Y + fwd.Y * WheelZ[i] + right.Y * WheelX[i]);
    }

    public sealed class ShuttleStop
    {
        public string Id, Name;
        public Vector3 Pos;
    }

    public sealed class Shuttle
    {
        public const int Price = 2;
        /// <summary>Tarif d'un trajet (v18, lot A) : le premier trajet du joueur est offert (0), les suivants coûtent <see cref="Price"/>.</summary>
        public static int FareFor(bool firstRideOffered) => firstRideOffered ? 0 : Price;
        /// <summary>Vitesse de croisière réelle du minibus (m/s) : ~50 km/h. Le trajet se fait à cette vitesse
        /// (profil de vitesse : <see cref="ShuttleProfile"/>) ; le temps peut être accéléré par un réglage explicite.</summary>
        public const float Speed = ShuttleProfile.Cruise;
        public const float StopRadius = 8f;

        public readonly RegionData Region;
        public readonly TrailNetwork Trails;
        /// <summary>Arrêts dans l'ordre de l'original.</summary>
        public readonly List<ShuttleStop> StopList = new List<ShuttleStop>();
        public readonly Dictionary<string, ShuttleStop> Stops = new Dictionary<string, ShuttleStop>();

        public Shuttle(RegionData region, TrailNetwork trails, Hamlets hamlets)
        {
            Region = region;
            Trails = trails;
            foreach (var id in new[] { "saint_aile", "port_thermique", "atterro_saint_aile", "atterro_port" })
            {
                var p = region.Poi(id);
                AddStop(id, p.Name, OnTrail(region.PoiPosition(id) + new Vector3(-10, 0, 10)));
            }
            // Crête du Soaring (v17) : arrêt de la navette à la pente-école, au bord du sentier d'accès direct.
            AddStop("deco_soaring", region.Poi("deco_soaring").Name, OnTrail(region.PoiPosition("deco_soaring")));
            foreach (var h in hamlets.List) AddStop(h.Id, h.Name, OnTrail(h.Pos));
            // v33 (révisé) : parkings des défis sommet, au bout de la route ou de la piste (après les hameaux : les indices existants
            // ne changent pas). Le point est exact (pas de recalage sur le sentier : le minibus s'arrête sur la dalle).
            foreach (var c in SummitChallenges.All())
                AddStop(c.Start, c.StartName, new Vector3(c.StartX, region.Hf.HeightAt(c.StartX, c.StartZ), c.StartZ));
        }

        void AddStop(string id, string name, Vector3 pos)
        {
            var s = new ShuttleStop { Id = id, Name = name, Pos = pos };
            StopList.Add(s);
            Stops[id] = s;
        }

        /// L'arrêt est posé au bord du chemin le plus proche.
        Vector3 OnTrail(Vector3 p)
        {
            int n = Trails.NearestNode(p);
            var q = Trails.NodePosition(n);
            if (Vector3.Distance(q, p) < 400f)
            {
                var off = new Vector2(p.X - q.X, p.Z - q.Z);
                var side = off.Length() > 1f ? Vector2.Normalize(off) * 4f : new Vector2(4, 0);
                return new Vector3(q.X + side.X, Region.Hf.HeightAt(q.X + side.X, q.Z + side.Y), q.Z + side.Y);
            }
            return p;
        }

        public string NearestStop(Vector3 pos)
        {
            foreach (var s in StopList)
                if (Vector3.Distance(s.Pos, pos) < StopRadius) return s.Id;
            return "";
        }

        /// <summary>Trajet d'un arrêt à l'autre par les chemins.</summary>
        public List<Vector3> Route(string fromId, string toId)
        {
            var a = Stops[fromId].Pos;
            var b = Stops[toId].Pos;
            var path = Trails.GetPointPath(Trails.NearestNode(a), Trails.NearestNode(b));
            path.Insert(0, a);
            path.Add(b);
            return path;
        }
    }
}
