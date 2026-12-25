using ChMickair.Game.UI.Kit;
using System;
using System.Collections.Generic;
using ChMickair.Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Canevas commun des fenêtres du Hike & Fly (dialogue, navette, sac) : par-dessus l'interface de jeu
// (ordre 20), en « Screen Space – Camera » comme le reste (il se rend aussi dans les captures).
// Les panneaux sont des colonnes à disposition automatique : leur hauteur suit le contenu.
namespace ChMickair.Game.HikeFly
{
    /// <summary>Barre de défilement d'une zone (v22) : active seulement si le contenu dépasse la zone, à chaque image.</summary>
    public sealed class ScrollBarFit : MonoBehaviour
    {
        public RectTransform Content, Viewport;
        public GameObject Bar;

        void LateUpdate() => Sync();

        /// <summary>Recalcule la barre (après une mise en page). Les captures d'éditeur n'ont pas de LateUpdate : la boutique
        /// l'appelle explicitement, avec la poignée de la zone (ScrollRect.Rebuild) pour que sa taille suive le contenu.</summary>
        public void Sync()
        {
            if (Content == null || Viewport == null || Bar == null) return;
            bool need = Content.rect.height > Viewport.rect.height + 1f;
            if (Bar.activeSelf != need) Bar.SetActive(need);
            var sr = GetComponent<ScrollRect>();
            if (sr != null && sr.content == Content) sr.Rebuild(CanvasUpdate.PostLayout);
        }

        /// <summary>Recalcule toutes les zones défilantes sous `root` (après une reconstruction de la fenêtre).</summary>
        public static void SyncAll(Transform root)
        {
            if (root == null) return;
            Canvas.ForceUpdateCanvases();
            foreach (var f in root.GetComponentsInChildren<ScrollBarFit>(true)) f.Sync();
        }
    }

    public sealed class HikeFlyUi
    {
        public readonly RectTransform Root;

        public HikeFlyUi(Camera cam)
        {
            var go = new GameObject("HikeFlyUI");
            var canvas = go.AddComponent<Canvas>();
            // Superposition d'écran, comme le HUD (PlayHud) : un canevas « Screen Space – Camera » placé à 0,1 m
            // d'une caméra à plusieurs km de l'origine déformait le texte (blocs, lettres manquantes) par
            // imprécision des flottants.
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UiTheme.RefSize;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            Root = (RectTransform)go.transform;
        }

        /// <summary>Panneau sombre dont la hauteur suit son contenu (colonne verticale, marges et espacement).</summary>
        public RectTransform Panel(string name, Vector2 anchor, Vector2 pivot, Vector2 pos, float width, float spacing, int pad)
        {
            var img = UiKit.Panel(Root, name, anchor, pivot, pos, new Vector2(width, 10f), 0.94f);
            var vlg = img.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(pad, pad, pad, pad);
            vlg.spacing = spacing;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fit = img.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            img.gameObject.AddComponent<ChMickair.Game.UI.Kit.GridFit>();   // lot V33 : hauteurs des enfants sur la grille
            return img.rectTransform;
        }

        /// <summary>Ligne horizontale (colonnes, boutons côte à côte).</summary>
        public static RectTransform Row(Transform parent, string name, float spacing)
        {
            var rt = UiKit.Obj(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(100f, 10f));
            var hlg = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = false;
            rt.gameObject.AddComponent<ChMickair.Game.UI.Kit.GridFit>();   // lot V33 : hauteurs des cellules sur la grille
            return rt;
        }

        /// <summary>Zone défilante de hauteur fixe (v20) : la fenêtre garde ses dimensions, le contenu défile (molette, stick,
        /// barre à droite). Renvoie la colonne de contenu (largeur de la zone, hauteur selon le contenu).
        /// flexibleWidth : la zone prend la largeur qui reste dans sa ligne (fiche de la boutique).</summary>
        public static RectTransform ScrollArea(Transform parent, string name, float width, float height, float spacing, bool flexibleWidth = false)
        {
            var root = UiKit.Obj(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(width, height));
            // v25 : la zone ne dessine rien hors de son cadre (la barre de défilement reste dans la liste, à tout corps de texte).
            root.gameObject.AddComponent<RectMask2D>();
            var le = root.gameObject.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            if (flexibleWidth) le.flexibleWidth = 1f;
            else { le.minWidth = width; le.preferredWidth = width; }
            var viewport = UiKit.Obj(root, "Zone", new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(width, height));
            UiKit.Stretch(viewport);
            viewport.offsetMax = new Vector2(-10f, 0f);   // place de la barre de défilement à droite
            viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            var content = UiKit.Obj(viewport, "Contenu", new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(width - 10f, 10f));
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);   // largeur de la zone
            content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = new Vector2(0f, 10f);
            content.anchoredPosition = Vector2.zero;
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fit = content.gameObject.AddComponent<ContentSizeFitter>();
            content.gameObject.AddComponent<ChMickair.Game.UI.Kit.GridFit>();   // lot V33
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = root.gameObject.AddComponent<ScrollRect>();
            sr.content = content;
            sr.viewport = viewport;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 24f;
            // v25 : la barre occupe toute la hauteur de la zone (ancrée en haut et en bas), jamais au-delà.
            var bar = UiKit.VScrollbar(root, "Defilement", new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(6f, height));
            var barRt = (RectTransform)bar.transform;
            barRt.anchorMin = new Vector2(1f, 0f);
            barRt.anchorMax = new Vector2(1f, 1f);
            barRt.pivot = new Vector2(1f, 0.5f);
            barRt.sizeDelta = new Vector2(6f, 0f);
            barRt.anchoredPosition = Vector2.zero;
            sr.verticalScrollbar = bar;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            // v22 : la barre n'existe à l'écran que si le contenu dépasse la zone (AutoHide seul restait affiché en retard).
            var barFit = root.gameObject.AddComponent<ScrollBarFit>();
            barFit.Content = content;
            barFit.Viewport = viewport;
            barFit.Bar = bar.gameObject;
            return content;
        }

        /// <summary>Colonne verticale (sans fond) dans une ligne ou un panneau.</summary>
        public static RectTransform Column(Transform parent, string name, float spacing)
        {
            var rt = UiKit.Obj(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(100f, 10f));
            var vlg = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fit = rt.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        /// <summary>Texte d'une ligne (une seule ligne, tronqué au besoin).</summary>
        public static TextMeshProUGUI Text(Transform parent, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var t = UiKit.Label(parent, "Texte", text, size, color, align, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(100f, size + 8f));
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        /// <summary>Paragraphe à retours à la ligne (largeur du panneau).</summary>
        public static TextMeshProUGUI Paragraph(Transform parent, string text, float size, Color color)
        {
            var t = UiKit.Paragraph(parent, "Paragraphe", size, color, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, 600f);
            t.text = text ?? "";
            t.gameObject.AddComponent<LayoutElement>().minHeight = size * 1.2f;
            return t;
        }

        /// <summary>Bouton sobre de hauteur fixe, étiré à la largeur de sa colonne.</summary>
        public static Button MakeButton(Transform parent, string label, Action onClick, float size = 16f, float height = 36f,
                                    TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, float width = 100f)
        {
            var b = UiKit.Button(parent, label, size, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(width, height), onClick, align);
            var le = b.gameObject.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            le.preferredWidth = width;
            return b;
        }

        /// <summary>Plein écran sombre et bloquant (fond d'une fenêtre modale).</summary>
        public static RectTransform Dim(Transform parent, string name)
        {
            var img = UiKit.Box(parent, name, new Color(0f, 0f, 0f, 0.72f), new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, Vector2.zero);
            UiKit.Stretch(img.rectTransform);
            img.raycastTarget = true;
            return img.rectTransform;
        }

        /// <summary>Focus sur le premier bouton (actif, dans l'ordre d'affichage) sous `root` ; sans effet s'il n'y en a pas.</summary>
        public static bool FocusFirst(Transform root)
        {
            var b = FirstButton(root);
            if (b == null) return false;
            Focus(b.gameObject);
            return true;
        }

        static Button FirstButton(Transform t)
        {
            foreach (Transform c in t)
            {
                if (!c.gameObject.activeInHierarchy) continue;
                var b = c.GetComponent<Button>();
                if (b != null && b.interactable) return b;
                var deeper = FirstButton(c);
                if (deeper != null) return deeper;
            }
            return null;
        }

        /// <summary>Focus clavier et manette sur un élément d'une fenêtre ouverte (bouton, ou premier bouton de l'objet).
        /// Sans effet si l'objet n'a rien de sélectionnable (texte seul).</summary>
        public static void Focus(GameObject go)
        {
            if (go == null || UiKit.Events == null) return;
            var sel = go.GetComponent<Selectable>() ?? go.GetComponentInChildren<Selectable>();
            if (sel != null && sel.interactable && sel.gameObject.activeInHierarchy) UiKit.Events.SetSelectedGameObject(sel.gameObject);
        }

        /// <summary>Met le texte d'un bouton à jour (sans reconstruire le bouton).</summary>
        public static void SetLabel(Button b, string text)
        {
            var t = b.GetComponentInChildren<TextMeshProUGUI>();
            UiKit.SetText(t, text);
        }

        /// <summary>Supprime les enfants d'une colonne (reconstruction du contenu).</summary>
        public static void Clear(Transform t)
        {
            if (t == null) return;   // fenêtre déjà détruite (menus reconstruits) : rien à vider
            var list = new List<GameObject>();
            foreach (Transform c in t) list.Add(c.gameObject);
            foreach (var go in list)
            {
                // v24 : éteint avant la destruction différée : un ancien bouton ne reçoit plus le focus à la reconstruction.
                go.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(go);
                else UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
