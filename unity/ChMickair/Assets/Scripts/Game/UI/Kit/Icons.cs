using System.Collections.Generic;
using UnityEngine;

// Icônes simples procédurales (refonte UI/UX, lot 0) : dessinées en code, sans image importée, donc sans licence à
// suivre. Chaque icône est une liste de formes élémentaires (disque, anneau, rectangle, segment, triangle) dans un
// carré unité (y vers le haut) ; la texture est rendue une fois (64 × 64, sur-échantillonnage 3 × 3) et mise en cache.
// La texture est blanche : la couleur du composant Image (Widgets.Icon) la teinte.
namespace ChMickair.Game.UI.Kit
{
    /// <summary>Icônes du kit : décollage, atterrissage, lieux, personnages, équipement, récompenses, commandes.</summary>
    public enum IconKind
    {
        Takeoff, Landing, Mountain, Village, Npc, Shop, School, Weather, Wind, Map, Bag, Settings, Trophy, Coin, Padlock, Arrow,
        Check, CableCar, ShuttleStop, Marker, Clock, Energy, Trail, Speed, Harness, Clothing,
        // Lot V33-LISIBILITE : icônes d'état (ItemStatuses.IconName) : à faire, en cours, à retenter, nouveau, conseillé.
        Todo, Play, Retry, Star, Flag,
    }

    public static class Icons
    {
        const int Size = 64;
        const int Sub = 3;
        static readonly Dictionary<IconKind, Sprite> Cache = new Dictionary<IconKind, Sprite>();

        /// <summary>Sprite de l'icône (rendu une fois, puis réutilisé).</summary>
        public static Sprite Get(IconKind kind)
        {
            if (Cache.TryGetValue(kind, out var cached) && cached != null) return cached;
            var shapes = Shapes(kind);
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < Sub; sy++)
                        for (int sx = 0; sx < Sub; sx++)
                        {
                            float u = (x + (sx + 0.5f) / Sub) / Size;
                            float v = (y + (sy + 0.5f) / Sub) / Size;
                            if (Inside(shapes, u, v)) hits++;
                        }
                    byte a = (byte)(255 * hits / (Sub * Sub));
                    px[y * Size + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
            sprite.name = "Icone " + kind;
            Cache[kind] = sprite;
            return sprite;
        }

        // Formes : Disque(cx, cy, r) · Anneau(cx, cy, r, épaisseur) · Boîte(x0, y0, x1, y1) · Segment(x0, y0, x1, y1, épaisseur)
        // · Triangle(ax, ay, bx, by, cx, cy).
        struct Shape
        {
            public char K;
            public float A, B, C, D, E, F;
            public Shape(char k, float a, float b, float c, float d, float e = 0f, float f = 0f)
            {
                K = k; A = a; B = b; C = c; D = d; E = e; F = f;
            }
        }

        static Shape Disc(float cx, float cy, float r) => new Shape('D', cx, cy, r, 0f);
        static Shape Ring(float cx, float cy, float r, float t) => new Shape('R', cx, cy, r, t);
        static Shape Box(float x0, float y0, float x1, float y1) => new Shape('B', x0, y0, x1, y1);
        static Shape Seg(float x0, float y0, float x1, float y1, float t) => new Shape('S', x0, y0, x1, y1, t);
        static Shape Tri(float ax, float ay, float bx, float by, float cx, float cy) => new Shape('T', ax, ay, bx, by, cx, cy);
        static Shape Hole(float x0, float y0, float x1, float y1) => new Shape('X', x0, y0, x1, y1);

        static Shape[] Shapes(IconKind kind)
        {
            switch (kind)
            {
                case IconKind.Takeoff:
                    return new[] { Seg(0.12f, 0.14f, 0.88f, 0.14f, 0.08f), Tri(0.5f, 0.9f, 0.2f, 0.45f, 0.8f, 0.45f) };
                case IconKind.Landing:
                    return new[] { Seg(0.12f, 0.14f, 0.88f, 0.14f, 0.08f), Tri(0.2f, 0.55f, 0.8f, 0.55f, 0.5f, 0.1f) };
                case IconKind.Mountain:
                    return new[] { Tri(0.04f, 0.14f, 0.42f, 0.86f, 0.8f, 0.14f), Tri(0.5f, 0.14f, 0.7f, 0.5f, 0.96f, 0.14f) };
                case IconKind.Village:
                    return new[] { Tri(0.06f, 0.52f, 0.5f, 0.92f, 0.94f, 0.52f), Box(0.2f, 0.1f, 0.8f, 0.56f) };
                case IconKind.Npc:
                    return new[] { Disc(0.5f, 0.72f, 0.19f), Box(0.22f, 0.06f, 0.78f, 0.5f) };
                case IconKind.Shop:
                    return new[] { Box(0.12f, 0.08f, 0.88f, 0.56f), Box(0.03f, 0.62f, 0.97f, 0.86f) };
                case IconKind.School:
                    return new[] { Tri(0.5f, 0.92f, 0.03f, 0.6f, 0.5f, 0.6f), Tri(0.5f, 0.92f, 0.97f, 0.6f, 0.5f, 0.6f), Box(0.24f, 0.2f, 0.76f, 0.5f) };
                case IconKind.Weather:
                    return new[] { Disc(0.38f, 0.6f, 0.2f), Seg(0.38f, 0.84f, 0.38f, 0.97f, 0.06f), Seg(0.02f, 0.6f, 0.14f, 0.6f, 0.06f),
                                   Disc(0.7f, 0.28f, 0.16f), Disc(0.86f, 0.3f, 0.13f), Box(0.56f, 0.16f, 0.96f, 0.3f) };
                case IconKind.Wind:
                    return new[] { Seg(0.08f, 0.74f, 0.86f, 0.74f, 0.08f), Seg(0.08f, 0.5f, 0.66f, 0.5f, 0.08f), Seg(0.08f, 0.26f, 0.78f, 0.26f, 0.08f) };
                case IconKind.Map:
                    return new[] { Seg(0.1f, 0.12f, 0.9f, 0.12f, 0.07f), Seg(0.1f, 0.88f, 0.9f, 0.88f, 0.07f), Seg(0.1f, 0.12f, 0.1f, 0.88f, 0.07f),
                                   Seg(0.9f, 0.12f, 0.9f, 0.88f, 0.07f), Seg(0.37f, 0.12f, 0.37f, 0.88f, 0.06f), Seg(0.63f, 0.12f, 0.63f, 0.88f, 0.06f) };
                case IconKind.Bag:       // sac à dos, comme BagIcons.Pack : rabat massif, poche évidée, bretelles, anse (lisible à 24 px)
                    return new[] { Box(0.2f, 0.06f, 0.8f, 0.6f), Box(0.14f, 0.66f, 0.86f, 0.88f), Ring(0.5f, 0.92f, 0.09f, 0.08f),
                                   Box(0.08f, 0.14f, 0.2f, 0.5f), Box(0.8f, 0.14f, 0.92f, 0.5f), Hole(0.32f, 0.14f, 0.68f, 0.38f) };
                case IconKind.Check:     // coche « réussie »
                    return new[] { Seg(0.16f, 0.5f, 0.4f, 0.24f, 0.13f), Seg(0.4f, 0.24f, 0.86f, 0.78f, 0.13f) };
                case IconKind.CableCar:  // gare du téléphérique : câble et cabine
                    return new[] { Seg(0.02f, 0.86f, 0.98f, 0.86f, 0.05f), Seg(0.5f, 0.86f, 0.5f, 0.68f, 0.06f), Box(0.26f, 0.22f, 0.74f, 0.66f), Hole(0.36f, 0.36f, 0.64f, 0.52f) };
                case IconKind.ShuttleStop:  // arrêt de navette : minibus, fenêtres évidées, roues
                    return new[] { Box(0.12f, 0.3f, 0.88f, 0.8f), Disc(0.28f, 0.22f, 0.1f), Disc(0.72f, 0.22f, 0.1f),
                                   Hole(0.2f, 0.5f, 0.42f, 0.68f), Hole(0.58f, 0.5f, 0.8f, 0.68f) };
                case IconKind.Marker:    // repère posé : épingle à trou
                    return new[] { Disc(0.5f, 0.64f, 0.32f), Tri(0.24f, 0.5f, 0.76f, 0.5f, 0.5f, 0.06f), Hole(0.42f, 0.56f, 0.58f, 0.72f) };
                case IconKind.Clock:     // horloge : cadran et aiguilles
                    return new[] { Ring(0.5f, 0.5f, 0.4f, 0.1f), Seg(0.5f, 0.5f, 0.5f, 0.76f, 0.09f), Seg(0.5f, 0.5f, 0.7f, 0.5f, 0.09f) };
                case IconKind.Energy:    // énergie : éclair
                    return new[] { Tri(0.62f, 0.96f, 0.2f, 0.52f, 0.52f, 0.52f), Tri(0.48f, 0.52f, 0.82f, 0.52f, 0.38f, 0.04f) };
                case IconKind.Trail:     // sentier : trois étapes reliées
                    return new[] { Disc(0.2f, 0.2f, 0.11f), Disc(0.5f, 0.5f, 0.11f), Disc(0.8f, 0.8f, 0.11f),
                                   Seg(0.2f, 0.2f, 0.5f, 0.5f, 0.07f), Seg(0.5f, 0.5f, 0.8f, 0.8f, 0.07f) };
                case IconKind.Speed:     // vitesse : cadran en demi-cercle et aiguille
                    return new[] { Ring(0.5f, 0.4f, 0.4f, 0.1f), Seg(0.5f, 0.4f, 0.78f, 0.7f, 0.09f), Disc(0.5f, 0.4f, 0.08f), Hole(0f, 0f, 1f, 0.34f) };
                case IconKind.Harness:   // sellette : bretelles et siège
                    return new[] { Seg(0.18f, 0.92f, 0.5f, 0.45f, 0.1f), Seg(0.82f, 0.92f, 0.5f, 0.45f, 0.1f), Box(0.22f, 0.16f, 0.78f, 0.36f) };
                case IconKind.Clothing:  // vêtement : veste avec manches et col évidé
                    return new[] { Box(0.3f, 0.14f, 0.7f, 0.8f), Seg(0.3f, 0.76f, 0.08f, 0.56f, 0.14f), Seg(0.7f, 0.76f, 0.92f, 0.56f, 0.14f), Hole(0.44f, 0.76f, 0.56f, 0.84f) };
                case IconKind.Settings:
                    return new[] { Seg(0.1f, 0.78f, 0.9f, 0.78f, 0.06f), Disc(0.3f, 0.78f, 0.1f), Seg(0.1f, 0.5f, 0.9f, 0.5f, 0.06f), Disc(0.7f, 0.5f, 0.1f),
                                   Seg(0.1f, 0.22f, 0.9f, 0.22f, 0.06f), Disc(0.45f, 0.22f, 0.1f) };
                case IconKind.Trophy:
                    return new[] { Box(0.28f, 0.42f, 0.72f, 0.84f), Ring(0.2f, 0.66f, 0.13f, 0.07f), Ring(0.8f, 0.66f, 0.13f, 0.07f),
                                   Box(0.44f, 0.26f, 0.56f, 0.42f), Box(0.24f, 0.08f, 0.76f, 0.24f) };
                case IconKind.Coin:
                    return new[] { Disc(0.5f, 0.5f, 0.42f) };
                case IconKind.Padlock:
                    return new[] { Ring(0.5f, 0.6f, 0.24f, 0.1f), Box(0.18f, 0.04f, 0.82f, 0.5f) };
                case IconKind.Todo:      // à faire : cercle vide (rien de coché)
                    return new[] { Ring(0.5f, 0.5f, 0.34f, 0.13f) };
                case IconKind.Play:      // en cours : triangle « lecture »
                    return new[] { Tri(0.26f, 0.1f, 0.26f, 0.9f, 0.9f, 0.5f) };
                case IconKind.Retry:     // à retenter : flèche circulaire (anneau ouvert, pointe vers le bas à droite)
                    return new[] { Ring(0.48f, 0.5f, 0.32f, 0.13f), Hole(0.5f, 0.56f, 1f, 1f), Tri(0.62f, 0.56f, 0.98f, 0.56f, 0.8f, 0.28f) };
                case IconKind.Star:      // nouveau : étoile à cinq branches
                    return StarShapes();
                case IconKind.Flag:      // conseillé : fanion sur sa hampe
                    return new[] { Seg(0.24f, 0.06f, 0.24f, 0.94f, 0.1f), Tri(0.24f, 0.94f, 0.24f, 0.48f, 0.88f, 0.71f) };
                default:
                    return new[] { Seg(0.3f, 0.14f, 0.7f, 0.5f, 0.1f), Seg(0.7f, 0.5f, 0.3f, 0.86f, 0.1f) };   // Arrow
            }
        }

        /// <summary>Étoile à cinq branches : un disque central et une pointe par branche.</summary>
        static Shape[] StarShapes()
        {
            var l = new List<Shape> { Disc(0.5f, 0.47f, 0.2f) };
            for (int i = 0; i < 5; i++)
            {
                float a = Mathf.PI / 2f + i * 2f * Mathf.PI / 5f, d = Mathf.PI / 5f;
                l.Add(Tri(0.5f + 0.48f * Mathf.Cos(a), 0.47f + 0.48f * Mathf.Sin(a),
                          0.5f + 0.2f * Mathf.Cos(a - d), 0.47f + 0.2f * Mathf.Sin(a - d),
                          0.5f + 0.2f * Mathf.Cos(a + d), 0.47f + 0.2f * Mathf.Sin(a + d)));
            }
            return l.ToArray();
        }

        static bool Inside(Shape[] shapes, float u, float v)
        {
            // Un trou (X) efface tout ce qui le recouvre, quelle que soit la forme qui l'a dessiné.
            foreach (var h in shapes)
                if (h.K == 'X' && u >= h.A && u <= h.C && v >= h.B && v <= h.D) return false;
            foreach (var s in shapes)
            {
                switch (s.K)
                {
                    case 'D':
                        if (Sq(u - s.A) + Sq(v - s.B) <= s.C * s.C) return true;
                        break;
                    case 'R':
                        {
                            float d = Mathf.Sqrt(Sq(u - s.A) + Sq(v - s.B));
                            if (Mathf.Abs(d - s.C) <= s.D * 0.5f) return true;
                            break;
                        }
                    case 'B':
                        if (u >= s.A && u <= s.C && v >= s.B && v <= s.D) return true;
                        break;
                    case 'S':
                        if (DistToSegment(u, v, s.A, s.B, s.C, s.D) <= s.E * 0.5f) return true;
                        break;
                    case 'T':
                        if (InTriangle(u, v, s.A, s.B, s.C, s.D, s.E, s.F)) return true;
                        break;
                }
            }
            return false;
        }

        static float Sq(float x) => x * x;

        static float DistToSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay;
            float len2 = dx * dx + dy * dy;
            float t = len2 > 0f ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / len2) : 0f;
            return Mathf.Sqrt(Sq(px - (ax + t * dx)) + Sq(py - (ay + t * dy)));
        }

        static bool InTriangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d1 = Cross(px, py, ax, ay, bx, by);
            float d2 = Cross(px, py, bx, by, cx, cy);
            float d3 = Cross(px, py, cx, cy, ax, ay);
            bool neg = d1 < 0f || d2 < 0f || d3 < 0f;
            bool pos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(neg && pos);
        }

        static float Cross(float px, float py, float ax, float ay, float bx, float by) =>
            (bx - ax) * (py - ay) - (by - ay) * (px - ax);
    }
}
