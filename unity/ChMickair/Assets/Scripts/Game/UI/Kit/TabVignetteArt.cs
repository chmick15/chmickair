using System.Collections.Generic;
using ChMickair.Sim.Hud;
using UnityEngine;

// Rastérise les vignettes d'onglets du menu pause (Sim/Hud/TabVignettes : formes vectorielles dans la palette de la charte) en sprites
// colorés 96 × 96, sur-échantillonnés 3 × 3, rendus une fois et mis en cache. Aucune image importée : rien à créditer.
namespace ChMickair.Game.UI.Kit
{
    public static class TabVignetteArt
    {
        const int Size = 96;
        const int Sub = 3;
        static readonly Dictionary<int, Sprite> Cache = new Dictionary<int, Sprite>();

        /// <summary>Sprite de la vignette de l'onglet (0 = Aller à … 5 = Réglages).</summary>
        public static Sprite Get(int tab)
        {
            if (Cache.TryGetValue(tab, out var cached) && cached != null) return cached;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float r = 0f, g = 0f, b = 0f;
                    int hits = 0;
                    for (int sy = 0; sy < Sub; sy++)
                        for (int sx = 0; sx < Sub; sx++)
                        {
                            var tone = TabVignettes.ToneAt(tab, (x + (sx + 0.5f) / Sub) / Size, (y + (sy + 0.5f) / Sub) / Size);
                            if (tone == VignetteTone.Clear) continue;
                            var c = TabVignettes.ColorOf(tone);
                            r += c.R; g += c.G; b += c.B;
                            hits++;
                        }
                    px[y * Size + x] = hits == 0
                        ? new Color32(0, 0, 0, 0)
                        : new Color32((byte)(255f * r / hits), (byte)(255f * g / hits), (byte)(255f * b / hits), (byte)(255 * hits / (Sub * Sub)));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
            sprite.name = "Vignette onglet " + tab;
            Cache[tab] = sprite;
            return sprite;
        }
    }
}
