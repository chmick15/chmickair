using System;
using System.Collections.Generic;
using ChMickair.Sim;
using UnityEngine;

// Icônes du sac (v29) : dessinées en code, aucune image importée. Chaque icône est une silhouette blanche de 64 × 64
// (lissée par 4 échantillons par case), teintée à l'affichage par le coloris de l'objet (RawImage.color). Une fois par icône,
// mise en cache. Repère : x vers la droite, y vers le haut, dans le carré unité [0 ; 1].
namespace ChMickair.Game.HikeFly
{
    public static class BagIcons
    {
        const int Size = 64;
        static readonly Dictionary<BagIcon, Texture2D> Cache = new Dictionary<BagIcon, Texture2D>();

        /// <summary>Icône dessinée (mise en cache), à teinter avec le coloris voulu.</summary>
        public static Texture2D Get(BagIcon icon)
        {
            if (Cache.TryGetValue(icon, out var t) && t != null) return t;
            t = Paint(icon);
            Cache[icon] = t;
            return t;
        }

        static Texture2D Paint(BagIcon icon)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "bag_" + icon,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[Size * Size];
            for (int j = 0; j < Size; j++)
                for (int i = 0; i < Size; i++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < 2; sy++)
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float x = (i + 0.25f + 0.5f * sx) / Size;
                            float y = (j + 0.25f + 0.5f * sy) / Size;
                            if (Inside(icon, x, y)) hits++;
                        }
                    px[j * Size + i] = new Color32(255, 255, 255, (byte)(hits * 255 / 4));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>La silhouette de l'icône contient-elle le point (x, y) ?</summary>
        static bool Inside(BagIcon icon, float x, float y)
        {
            switch (icon)
            {
                case BagIcon.Water:       // gourde : corps, col, bouchon
                    return Box(x, y, 0.34f, 0.08f, 0.66f, 0.72f) || Box(x, y, 0.42f, 0.72f, 0.58f, 0.82f) || Box(x, y, 0.36f, 0.82f, 0.64f, 0.92f);
                case BagIcon.Food:        // barre de céréales, enveloppe fendue au milieu
                    return Box(x, y, 0.06f, 0.32f, 0.94f, 0.68f) && !Box(x, y, 0.47f, 0.32f, 0.53f, 0.68f);
                case BagIcon.Cord:        // cordelette enroulée
                    return Ring(x, y, 0.5f, 0.5f, 0.34f, 0.12f) || Ring(x, y, 0.5f, 0.5f, 0.12f, 0.1f);
                case BagIcon.Battery:     // pile : cadre et borne
                    return (Box(x, y, 0.12f, 0.3f, 0.8f, 0.7f) && !Box(x, y, 0.2f, 0.38f, 0.72f, 0.62f)) || Box(x, y, 0.8f, 0.42f, 0.9f, 0.58f);
                case BagIcon.Poles:       // deux bâtons en V
                    return Seg(x, y, 0.2f, 0.05f, 0.55f, 0.95f, 0.08f) || Seg(x, y, 0.8f, 0.05f, 0.45f, 0.95f, 0.08f);
                case BagIcon.Crampons:    // barre et quatre pointes
                    return Box(x, y, 0.08f, 0.6f, 0.92f, 0.74f) || Tooth(x, y, 0.18f) || Tooth(x, y, 0.39f) || Tooth(x, y, 0.61f) || Tooth(x, y, 0.82f);
                case BagIcon.Pass:        // billet à encoches
                    return Box(x, y, 0.04f, 0.22f, 0.96f, 0.78f) && !Disc(x, y, 0.04f, 0.5f, 0.1f) && !Disc(x, y, 0.96f, 0.5f, 0.1f)
                        && !Box(x, y, 0.3f, 0.46f, 0.7f, 0.5f);
                case BagIcon.Map:         // carte pliée, trajet en pointillé
                    return (Box(x, y, 0.12f, 0.1f, 0.88f, 0.9f) && !Box(x, y, 0.19f, 0.17f, 0.81f, 0.83f))
                        || Disc(x, y, 0.3f, 0.3f, 0.07f) || Disc(x, y, 0.7f, 0.7f, 0.07f) || Seg(x, y, 0.3f, 0.3f, 0.7f, 0.7f, 0.04f);
                case BagIcon.Parcel:      // colis, ficelé en croix
                    return Box(x, y, 0.12f, 0.2f, 0.88f, 0.84f) && !Box(x, y, 0.44f, 0.2f, 0.56f, 0.84f) && !Box(x, y, 0.12f, 0.44f, 0.88f, 0.56f);
                case BagIcon.Keepsake:    // souvenir : pastille pleine
                    return Disc(x, y, 0.5f, 0.5f, 0.4f);
                case BagIcon.Compass:     // boussole : cercle et aiguille
                    return Ring(x, y, 0.5f, 0.5f, 0.4f, 0.09f) || Disc(x, y, 0.5f, 0.5f, 0.07f) || Seg(x, y, 0.5f, 0.5f, 0.64f, 0.72f, 0.1f);
                case BagIcon.Lamp:        // lampe frontale : manche, collerette, tête
                    return Box(x, y, 0.36f, 0.05f, 0.64f, 0.52f) || Box(x, y, 0.2f, 0.52f, 0.8f, 0.6f) || Box(x, y, 0.3f, 0.6f, 0.7f, 0.9f);
                case BagIcon.Whistle:     // sifflet : anneau et tube
                    return Ring(x, y, 0.32f, 0.5f, 0.24f, 0.12f) || Box(x, y, 0.5f, 0.4f, 0.9f, 0.6f);
                case BagIcon.Pack:        // sac à dos (v31) : rabat massif, poche évidée, bretelles et anse, lisible dès 24 px
                    return (Box(x, y, 0.2f, 0.06f, 0.8f, 0.6f) && !Box(x, y, 0.32f, 0.14f, 0.68f, 0.38f))
                        || Box(x, y, 0.14f, 0.66f, 0.86f, 0.88f)
                        || Ring(x, y, 0.5f, 0.92f, 0.09f, 0.08f) && y < 0.97f
                        || Box(x, y, 0.08f, 0.14f, 0.2f, 0.5f) || Box(x, y, 0.8f, 0.14f, 0.92f, 0.5f);
                case BagIcon.Glasses:     // lunettes de soleil
                    return Ring(x, y, 0.27f, 0.5f, 0.2f, 0.1f) || Ring(x, y, 0.73f, 0.5f, 0.2f, 0.1f) || Box(x, y, 0.42f, 0.5f, 0.58f, 0.58f);
                case BagIcon.Anemometer:  // anémomètre : mât et trois coupelles
                    return Box(x, y, 0.46f, 0.05f, 0.54f, 0.8f) || Disc(x, y, 0.2f, 0.8f, 0.14f) || Disc(x, y, 0.8f, 0.8f, 0.14f) || Disc(x, y, 0.5f, 0.92f, 0.1f);
                case BagIcon.Vario:       // variomètre : cadran et aiguille
                    return Ring(x, y, 0.5f, 0.5f, 0.4f, 0.09f) || Seg(x, y, 0.5f, 0.5f, 0.75f, 0.78f, 0.09f) || Disc(x, y, 0.5f, 0.5f, 0.08f);
                case BagIcon.Radio:       // radio : boîtier à grille et antenne
                    return (Box(x, y, 0.18f, 0.08f, 0.82f, 0.6f) && !Box(x, y, 0.3f, 0.2f, 0.7f, 0.36f)) || Seg(x, y, 0.5f, 0.6f, 0.78f, 0.95f, 0.07f);
                case BagIcon.Gps:         // GPS : cercle de visée et point
                    return Ring(x, y, 0.5f, 0.5f, 0.42f, 0.09f) || Disc(x, y, 0.5f, 0.5f, 0.16f);
                default:                  // inconnu : losange
                    return Math.Abs(x - 0.5f) + Math.Abs(y - 0.5f) <= 0.4f;
            }
        }

        static bool Box(float x, float y, float x0, float y0, float x1, float y1) => x >= x0 && x <= x1 && y >= y0 && y <= y1;

        static bool Disc(float x, float y, float cx, float cy, float r)
        {
            float dx = x - cx, dy = y - cy;
            return dx * dx + dy * dy <= r * r;
        }

        static bool Ring(float x, float y, float cx, float cy, float r, float w)
        {
            float dx = x - cx, dy = y - cy;
            float d2 = dx * dx + dy * dy, lo = r - w * 0.5f, hi = r + w * 0.5f;
            return d2 >= lo * lo && d2 <= hi * hi;
        }

        /// <summary>Segment de largeur w (distance du point au segment ≤ w/2).</summary>
        static bool Seg(float x, float y, float ax, float ay, float bx, float by, float w)
        {
            float vx = bx - ax, vy = by - ay;
            float len2 = vx * vx + vy * vy;
            float t = len2 <= 0f ? 0f : Mathf.Clamp01(((x - ax) * vx + (y - ay) * vy) / len2);
            float px = ax + vx * t - x, py = ay + vy * t - y;
            return px * px + py * py <= w * w * 0.25f;
        }

        /// <summary>Pointe de crampon : triangle pointant vers le bas, sous la barre (y de 0,06 à 0,6).</summary>
        static bool Tooth(float x, float y, float cx)
        {
            if (y < 0.06f || y > 0.6f) return false;
            float t = (0.6f - y) / 0.54f;   // 0 à la base, 1 à la pointe
            return Math.Abs(x - cx) <= 0.08f * (1f - t);
        }
    }
}
