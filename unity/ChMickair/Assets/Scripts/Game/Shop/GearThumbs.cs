using System;
using System.Collections.Generic;
using ChMickair.Game.UI;
using ChMickair.Sim;
using UnityEngine;

// Vignettes 3D des articles de la boutique : chaque article est rendu une fois (GearPreview, cadrage voulu : la voile
// pour une voile, le pilote pour le reste, dans son coloris) dans une RenderTexture carrée, mise en cache.
// Les vignettes sont affichées avec leur ratio (RawImage dans un AspectRatioFitter, jamais étirées).
// Rendu en file (v19), en DEUX temps (v22) : une image on applique le look de l'article (couleurs, formes : état partagé
// par toutes les scènes), l'image suivante on le rend (le pilote et les matières sont alors en place), puis on remet en
// place l'équipement réel et le look des aperçus affichés. Pendant la file, les autres aperçus gardent leur dernière image
// (GearPreview.Busy), pour que la boutique ne montre jamais la couleur d'une vignette. Le cache est vidé après un achat,
// un équipement ou une vente (Clear) : les coloris changent.
namespace ChMickair.Game.Shop
{
    public static class GearThumbs
    {
        public const int Size = 256;
        static GearPreview _stage;
        static readonly Dictionary<string, RenderTexture> Cache = new Dictionary<string, RenderTexture>();
        // File d'attente : article → (inventaire, caméra, callbacks). Un article n'est mis qu'une fois en file.
        static readonly Queue<string> Pending = new Queue<string>();
        static readonly Dictionary<string, PendingRender> Waiting = new Dictionary<string, PendingRender>();
        // Article appliqué à l'image précédente, en attente de son rendu (étape 2).
        static string _appliedArticle;
        static PendingRender _applied;
        static bool _busy;
        static Inventory _lastInv;

        sealed class PendingRender
        {
            public Inventory Inv;
            public Camera Cam;
            public readonly List<Action<Texture>> Done = new List<Action<Texture>>();
        }

        /// <summary>Vignette déjà rendue (cache), sinon null : l'article est mis en file et `done` reçoit la vignette
        /// quand Pump l'a rendue (une par image). `done` peut être null.</summary>
        public static Texture Request(Inventory inv, string article, Camera cam, Action<Texture> done)
        {
            if (!ShopCatalog.Exists(article)) return null;
            if (Cache.TryGetValue(article, out var rt) && rt != null) return rt;
            if (!Waiting.TryGetValue(article, out var p))
            {
                p = new PendingRender { Inv = inv, Cam = cam };
                Waiting[article] = p;
                Pending.Enqueue(article);
            }
            if (done != null) p.Done.Add(done);
            return null;
        }

        /// <summary>Rend les vignettes de la file, une par image en deux temps (appliquer, puis rendre à l'image suivante).
        /// Appelé à chaque image par ValleyBootstrap.Frame : le jeu et les captures (qui n'utilisent pas Update) les rendent
        /// de la même façon. Une image : rendu de la vignette appliquée à l'image précédente, puis application de la suivante.</summary>
        public static void Pump()
        {
            if (_appliedArticle != null)
            {
                string article = _appliedArticle;
                var p = _applied;
                _appliedArticle = null;
                _applied = null;
                Waiting.Remove(article);
                var tex = Capture(article);
                foreach (var cb in p.Done) cb?.Invoke(tex);
            }
            while (Pending.Count > 0)
            {
                string next = Pending.Dequeue();
                if (!Waiting.TryGetValue(next, out var p)) continue;
                // Déjà rendue (rendu hors file) : on prend le cache, sans rendre une seconde fois.
                if (Cache.TryGetValue(next, out var cached) && cached != null)
                {
                    Waiting.Remove(next);
                    foreach (var cb in p.Done) cb?.Invoke(cached);
                    continue;
                }
                Apply(p.Inv, next, p.Cam);
                _appliedArticle = next;
                _applied = p;
                break;
            }
            if (_appliedArticle == null) Settle();
        }

        /// <summary>Nombre de vignettes en attente (captures, tests : savoir si la file est vide).</summary>
        public static int PendingCount => Waiting.Count;

        /// <summary>Vignette de l'article, rendue tout de suite (hors file) ; null si la scène n'est pas prête.</summary>
        public static Texture Of(Inventory inv, string article, Camera cam)
        {
            if (!ShopCatalog.Exists(article)) return null;
            if (Cache.TryGetValue(article, out var rt) && rt != null) return rt;
            Apply(inv, article, cam);
            var tex = Capture(article);
            Waiting.Remove(article);
            Settle();
            return tex;
        }

        /// <summary>Étape 1 : met le look de l'article en place (formes, couleurs, accessoires) et le montre dans la scène des
        /// vignettes. Rien n'est encore copié dans la texture du cache.</summary>
        static void Apply(Inventory inv, string article, Camera cam)
        {
            _stage = GearPreview.Get("vignettes", new Vector3(-600f, -4000f, 0f), Size, Size, cam);
            _stage.SetThumbnailMode(true);       // v21 : fond transparent, pas de case grise derrière le pilote ou la voile
            _stage.SetVisible(true);
            // v22 : sellette et secours se voient sur le buste (tenue rapprochée), pas sur la silhouette entière.
            var slot = ShopCatalog.SlotOf(article);
            // v23 : la vignette d'une sellette montre la sellette seule (cadrage Sellette : pilote assis, trois quarts arrière,
            // airbag, dossier et cocon), et non la veste. Le secours reste sur le buste, de trois quarts arrière (sac dans le dos).
            var shot = slot == ShopSlot.Rescue ? GearShot.Outfit : slot == ShopSlot.Headwear || slot == ShopSlot.Neck ? GearShot.Head : GearPreview.ShotOf(slot);   // couvre-chef et tour de cou : gros plan de la tête
            _stage.Show(GearLook.PreviewLook(inv, article), shot);
            if (slot == ShopSlot.Rescue) _stage.SetView(160f, 6f, 1f);
            // Sellette : plus serrée que l'aperçu, pour qu'elle se lise à la taille d'une ligne (même vue de trois quarts).
            if (slot == ShopSlot.Harness) _stage.SetView(_stage.Yaw, _stage.Pitch, 0.66f);
            _lastInv = inv;
            _busy = true;
            GearPreview.Busy = true;
        }

        /// <summary>Étape 2 : rend la scène (look remis en place au cas où une autre scène l'aurait changé), copie la texture
        /// dans le cache et masque la scène des vignettes.</summary>
        static Texture Capture(string article)
        {
            if (_stage == null || !_stage.Alive) return null;
            _stage.Reapply();
            _stage.Tick(0f);
            var rt = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32) { name = "Vignette_" + article };
            rt.Create();
            Graphics.Blit(_stage.Texture, rt);
            _stage.SetVisible(false);
            _stage.SetThumbnailMode(false);
            Cache[article] = rt;
            return rt;
        }

        /// <summary>Fin de la file : l'équipement réel et le look des aperçus affichés reviennent, les autres aperçus reprennent
        /// leur rendu. Sans effet si aucune vignette n'a été rendue depuis.</summary>
        static void Settle()
        {
            if (!_busy) return;
            _busy = false;
            GearPreview.Busy = false;
            if (_lastInv != null) GearLook.Apply(_lastInv);
            GearPreview.ReapplyVisible();
        }

        /// <summary>Vide le cache et la file (langue, achat, équipement, vente : les vignettes se refont à la demande).</summary>
        public static void Clear()
        {
            // v20 : les vignettes sont détruites (pas seulement libérées du GPU) : l'objet RenderTexture ne reste pas en mémoire.
            foreach (var kv in Cache)
            {
                if (kv.Value == null) continue;
                kv.Value.Release();
                if (Application.isPlaying) UnityEngine.Object.Destroy(kv.Value);
                else UnityEngine.Object.DestroyImmediate(kv.Value);
            }
            Cache.Clear();
            Pending.Clear();
            Waiting.Clear();
            _appliedArticle = null;
            _applied = null;
            if (_stage != null && _stage.Alive && _stage.Visible) _stage.SetVisible(false);
            Settle();
        }
    }
}
