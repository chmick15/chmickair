using System;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Kit commun de l'interface (refonte UI/UX, phase 1, agent UI-1 ; espacements 8/16/32, lot V33) : fabriques de panneaux, textes, boutons, onglets,
// lignes de liste, cartes, jauges, badges et infobulles de touche, tous en couleurs et tailles de UiTheme.
// Les composants s'appuient sur UiKit (boutons avec focus manette, champs, cadres) : un bouton du kit a donc la même
// navigation qu'un bouton existant, seule son apparence change. Coordonnées : ancre, pivot, position et taille en
// pixels de référence (voir UiTheme), comme UiKit.
namespace ChMickair.Game.UI.Kit
{
    public static class Widgets
    {
        // ------------------------------------------------------------------ panneaux

        /// <summary>Panneau sombre translucide, filet fin et, si demandé, barre d'accent colorée à gauche (alerte, objectif).</summary>
        public static Image Panel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Tone? accent = null,
                                  string title = null)
        {
            // Filet : un cadre un peu plus grand, placé derrière (un Outline éclaircirait le fond translucide).
            var edge = UiKit.Box(parent, name + " filet", UiTheme.PanelEdge, anchor, pivot, pos, size + new Vector2(2f, 2f));
            var img = UiKit.Box(parent, name, UiTheme.Panel, anchor, pivot, pos, size);
            UiKit.Soften(img);   // bloc 3 : dégradé doux (le bas plus sombre)
            FitEdge(edge.rectTransform, img.rectTransform);
            if (accent.HasValue)
                UiKit.Box(img.rectTransform, "Accent", UiTheme.ToneColor(accent.Value), UiKit.TopLeft, UiKit.TopLeft, Vector2.zero,
                          new Vector2(UiTheme.AccentBar, size.y));
            if (!string.IsNullOrEmpty(title))
            {
                // Titre doré en haut, filet d'accent dessous : même marque sur tous les panneaux titrés.
                // Marge : le padding du titre (16) ; titre sur 32 px, filet d'accent 8 px dessous (échelle 8 / 16 / 32).
                float pad = UiTheme.Pad(TextSize.Heading);
                float x = pad + (accent.HasValue ? UiTheme.AccentBar : 0f);
                Text(img.rectTransform, "Titre", title, TextSize.Heading, UiKit.TopLeft, UiKit.TopLeft,
                     new Vector2(x, -pad), new Vector2(size.x - x - pad, 32f), TextAlignmentOptions.MidlineLeft, UiTheme.Accent);
                UiKit.Box(img.rectTransform, "Filet d'accent", UiTheme.Accent, UiKit.TopLeft, UiKit.TopLeft,
                          new Vector2(x, -(pad + 32f + UiTheme.Space.Tight)), new Vector2(size.x - x - pad, 2f), UiKit.Pixel);
            }
            return img;
        }

        /// <summary>Pose le filet exactement autour du panneau (1 px de chaque côté) : sans cela, le recalage sur la grille de 8 px
        /// l'élargissait jusqu'à 8 px, et un liseré gris épais dépassait à droite et en bas (visible dans Météo, retour client du 14/12/2026).</summary>
        public static void FitEdge(RectTransform edge, RectTransform panel)
        {
            if (edge == null || panel == null) return;
            edge.anchorMin = panel.anchorMin;
            edge.anchorMax = panel.anchorMax;
            edge.pivot = panel.pivot;
            edge.sizeDelta = panel.sizeDelta + new Vector2(2f, 2f);
            edge.anchoredPosition = panel.anchoredPosition + new Vector2(2f * panel.pivot.x - 1f, 2f * panel.pivot.y - 1f);
        }

        /// <summary>Contour fin (1 px) d'un champ de texte : l'image du champ devient le filet (Brume 45 %), un fond Nuit 80 % la
        /// recouvre à 1 px du bord. Tout est dans le champ (il peut être placé par une mise en page ou masqué sans laisser de reste).
        /// Texte AAA et indice AA sur ce fond (paires « Champ » de BrandPaletteTests).</summary>
        public static void FieldSkin(Image bg)
        {
            bg.color = InstrumentTheme.FieldEdge;
            var fill = UiKit.Box(bg.rectTransform, "Fond", InstrumentTheme.FieldFill, UiKit.TopLeft, UiKit.TopLeft, Vector2.zero, Vector2.zero, UiKit.Rounded);
            fill.type = Image.Type.Sliced;
            fill.raycastTarget = false;
            UiKit.Stretch(fill.rectTransform);
            fill.rectTransform.offsetMin = new Vector2(1f, 1f);
            fill.rectTransform.offsetMax = new Vector2(-1f, -1f);
            fill.transform.SetAsFirstSibling();
        }

        /// <summary>Carte : titre coloré et texte d'explication dans un panneau (vignette d'une liste, d'un défi, d'un bilan).</summary>
        public static RectTransform Card(Transform parent, string name, string title, string body, Tone tone,
                                         Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = (RectTransform)Panel(parent, name, anchor, pivot, pos, size, tone).transform;
            float pad = UiTheme.Space.Default;
            float inner = size.x - 2f * pad - UiTheme.AccentBar;
            Text(rt, "Titre", title, TextSize.Heading, UiKit.TopLeft, UiKit.TopLeft,
                 new Vector2(pad + UiTheme.AccentBar, -pad), new Vector2(inner, 32f),
                 TextAlignmentOptions.MidlineLeft, UiTheme.ToneColor(tone));
            var text = Paragraph(rt, "Texte", TextSize.Body, UiKit.TopLeft, UiKit.TopLeft,
                      new Vector2(pad + UiTheme.AccentBar, -(pad + 32f + UiTheme.Space.Tight)), inner);
            UiKit.SetText(text, body);
            return rt;
        }

        // ------------------------------------------------------------------ textes

        /// <summary>Texte d'une ligne, à la taille du thème et à la couleur de son rôle (ou `color`).</summary>
        public static TextMeshProUGUI Text(Transform parent, string name, string text, TextSize size, Vector2 anchor, Vector2 pivot,
                                           Vector2 pos, Vector2 sz, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, Color? color = null)
            => UiKit.Label(parent, name, text, UiTheme.Size(size), color ?? UiTheme.TextFor(size), align, anchor, pivot, pos, sz, true);

        /// <summary>Texte sur plusieurs lignes (aide, description) : taille de corps, interligne du thème.</summary>
        public static TextMeshProUGUI Paragraph(Transform parent, string name, TextSize size, Vector2 anchor, Vector2 pivot, Vector2 pos,
                                                float width, Color? color = null)
            => UiKit.Paragraph(parent, name, UiTheme.Size(size), color ?? UiTheme.TextFor(size), anchor, pivot, pos, width);

        /// <summary>Titre de section (doré, taille « Titre de section »), avec un filet dessous si `rule`.</summary>
        public static TextMeshProUGUI Heading(Transform parent, string text, Vector2 anchor, Vector2 pivot, Vector2 pos, float width, bool rule = false)
        {
            var t = Text(parent, "Titre de section", text, TextSize.Heading, anchor, pivot, pos, new Vector2(width, 32f));
            if (rule)
                UiKit.Box(parent, "Filet", UiTheme.Rule, anchor, pivot, new Vector2(pos.x, pos.y - 32f - UiTheme.Space.Tight), new Vector2(width, 1f), UiKit.Pixel);
            return t;
        }

        // ------------------------------------------------------------------ boutons

        /// <summary>Bouton du kit : rôle (couleurs), libellé et clic. Focus clavier et manette = cadre doré d'UiKit.</summary>
        public static Button Button(Transform parent, string label, Role role, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 sz,
                                    Action onClick, TextSize size = TextSize.Body)
        {
            var b = UiKit.Button(parent, label, UiTheme.Size(size), anchor, pivot, pos, sz, onClick);
            Style(b, role);
            return b;
        }

        /// <summary>Applique un rôle à un bouton existant (couleurs au repos, survol, clic ; le focus reste doré).</summary>
        public static void Style(Button b, Role role)
        {
            if (b == null) return;
            UiTheme.RoleColors(role, out var idle, out var high, out var press);
            UiKit.Tint(b, idle, high, press);
            // Bouton principal : fond or, texte encre (contraste ≥ 7:1). Le focus (fond or clair) garde l'encre.
            if (role == Role.Primary)
            {
                var label = b.GetComponentInChildren<TMP_Text>();
                if (label != null) label.color = UiTheme.Ink;
            }
        }

        /// <summary>État « choisi » d'un bouton de bascule : onglet actif, ligne de liste sélectionnée, option en cours.
        /// Le soulignement doré (onglets) reste à la charge de l'écran.</summary>
        public static void ToggleStyle(Button b, bool on)
        {
            if (b == null) return;
            // Choisi : l'accent or sourd, À L'ÉCRAN (ForTint : sans cela le produit des deux teintes le rendait brun, texte illisible),
            // texte et icônes en encre (≥ 4,5:1) ; non choisi : l'ardoise (30 %), texte clair.
            if (on) UiKit.Tint(b, UiTheme.ForTint(UiTheme.TabOn), UiTheme.ForTint(UiTheme.TabOnHigh), UiTheme.ForTint(UiTheme.SurfacePress));
            else UiKit.Tint(b, UiTheme.TabOff, UiTheme.TabOffHigh, UiTheme.TabOffPress);
            var focus = b.GetComponent<UiKit.FocusLabel>();
            if (focus == null || !focus.IsOn)
            {
                var label = b.GetComponentInChildren<TMP_Text>();
                if (label != null && label.GetComponent<UiKit.KeepColor>() == null) label.color = on ? UiTheme.Ink : UiTheme.TextPrimary;
            }
            var iconFocus = b.GetComponent<IconFocus>();
            foreach (var img in b.GetComponentsInChildren<Image>(true))
                if (img.name.StartsWith("Icone ", StringComparison.Ordinal))
                {
                    img.color = on ? UiTheme.Ink : UiTheme.TextPrimary;
                    if (iconFocus != null && iconFocus.Icon == img) iconFocus.Idle = img.color;
                }
        }

        /// <summary>Icône posée à gauche d'un élément : la couleur est celle de `color` (blanc par défaut dans le kit).</summary>
        public static Image Icon(Transform parent, IconKind kind, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
            => UiKit.Box(parent, "Icone " + kind, color, anchor, pivot, pos, size, Icons.Get(kind));

        /// <summary>Icône qui passe en encre sombre quand l'élément a le focus (sur fond doré), et reprend sa couleur après.</summary>
        public static void FollowFocus(Button b, Image icon)
        {
            if (b == null || icon == null) return;
            var f = b.gameObject.AddComponent<IconFocus>();
            f.Icon = icon;
            f.Idle = icon.color;
        }

        /// <summary>Carte de liste : vignette (icône) à gauche, titre et sous-titre, valeur à droite. Fond ardoise ; choisie = accent doré.
        /// Le focus est doré (UiKit) et les textes et l'icône passent en encre sombre.</summary>
        public static Button ListCard(Transform parent, string title, string subtitle, string value, IconKind? icon, Color iconColor,
                                      bool selected, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 sz, Action onClick)
        {
            var b = UiKit.Button(parent, "", UiTheme.Size(TextSize.Body), anchor, pivot, pos, sz, onClick, TextAlignmentOptions.MidlineLeft);
            // Choisie : fond doré et texte encre (contraste ≥ 4,5:1) ; au repos : carte sombre (texte atténué lisible).
            // V33-LISIBILITE : couleurs passées par ForTint (sinon la carte sortait noire et la carte choisie brune).
            CardTint(b, selected);
            Color text = selected ? UiTheme.Ink : UiTheme.TextPrimary;
            Color sub = selected ? UiTheme.Ink : UiTheme.TextMuted;
            var rt = (RectTransform)b.transform;
            float left = UiTheme.Space.Default;
            Image iconImg = null;
            if (icon.HasValue)
            {
                iconImg = Icon(rt, icon.Value, iconColor, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(left, 0f), new Vector2(32f, 32f));
                left += 32f + UiTheme.Space.Default;
            }
            float valueW = string.IsNullOrEmpty(value) ? 0f : 128f;
            float textW = sz.x - left - valueW - UiTheme.Space.Default;
            // Titre et sous-titre : deux lignes de 24 px, séparées de 8 px (échelle serrée) et centrées sur la carte.
            float titleY = string.IsNullOrEmpty(subtitle) ? 0f : 12f;
            var t = UiKit.Label(rt, "Titre", title, UiTheme.Size(TextSize.Body), text, TextAlignmentOptions.MidlineLeft,
                                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(left, titleY), new Vector2(textW, 24f));
            // Titre et sous-titre se réduisent pour tenir dans la carte (légende plus large en 18 px, lot V33).
            UiKit.Shrinkable(t, 0.8f);
            if (!string.IsNullOrEmpty(subtitle))
            {
                var subT = UiKit.Label(rt, "Sous-titre", subtitle, UiTheme.Size(TextSize.Caption), sub, TextAlignmentOptions.MidlineLeft,
                                      new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(left, -12f), new Vector2(textW, 24f));
                UiKit.Shrinkable(subT, 0.8f);
            }
            if (!string.IsNullOrEmpty(value))
                UiKit.Label(rt, "Valeur", value, UiTheme.Size(TextSize.Body), selected ? UiTheme.Ink : UiTheme.TextSecondary, TextAlignmentOptions.MidlineRight,
                            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-UiTheme.Space.Default, 0f), new Vector2(valueW, 24f));
            if (iconImg != null) FollowFocus(b, iconImg);
            return b;
        }

        // ------------------------------------------------------------------ états (lot V33-LISIBILITE)

        /// <summary>Pastille d'état : icône + libellé dans la couleur de l'état, sur fond sombre (« équipé » : fond doré plein,
        /// encre). Hauteur 24 ; la largeur suit le texte (au plus `maxWidth`). Renvoie la pastille (sa largeur est celle
        /// de sizeDelta.x).</summary>
        public static RectTransform StatusChip(Transform parent, ItemStatus status, string text, Vector2 anchor, Vector2 pivot, Vector2 pos,
                                               float maxWidth = 256f)
        {
            bool filled = ItemStatuses.Filled(status);
            var c = UiTheme.Status(status);
            var root = UiKit.Obj(parent, "Etat " + status, anchor, pivot, pos, new Vector2(maxWidth, 24f));
            var bg = UiKit.Box(root, "Fond", filled ? c : UiTheme.StatusChipFill, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            UiKit.Stretch(bg.rectTransform);
            bg.raycastTarget = false;
            var ink = filled ? UiTheme.Ink : c;
            var icon = Icon(root, UiTheme.StatusIcon(status), ink, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(UiTheme.Space.Tight, 0f), new Vector2(16f, 16f));
            icon.raycastTarget = false;
            var label = UiKit.Label(root, "Libelle", text ?? UiTheme.StatusLabel(status), UiTheme.Size(TextSize.Caption), ink,
                                    TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                                    new Vector2(32f, 0f), new Vector2(maxWidth - 40f, 24f), false);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;   // plus de « … » : le texte se réduit
            label.gameObject.AddComponent<UiKit.KeepColor>();
            label.ForceMeshUpdate();
            float w = Mathf.Min(maxWidth, Mathf.Ceil((32f + label.preferredWidth + UiTheme.Space.Tight) / 8f) * 8f);
            root.sizeDelta = new Vector2(w, 24f);
            label.rectTransform.sizeDelta = new Vector2(w - 40f, 24f);
            UiKit.Shrinkable(label, 0.7f);   // trop long pour la place : réduit jusqu'à 70 %
            return root;
        }

        /// <summary>Carte de liste avec état (Défis, lieux, articles) : barre de l'état à gauche (4 px), icône de l'état, titre,
        /// ligne d'état (libellé et condition) dans la couleur de l'état, valeur à droite (récompense). Fait : titre atténué.
        /// Choisie : fond doré, textes et icône en encre (le libellé reste écrit : la couleur n'est jamais seule).</summary>
        /// <param name="reserveRight">Place gardée à droite (récompense) : le titre et la ligne d'état s'arrêtent avant. Le titre
        /// garde la taille du texte et passe sur deux lignes au besoin (la carte grandit de 24 px) au lieu de rétrécir.</param>
        public static Button StatusCard(Transform parent, string title, string statusLine, ItemStatus status, string value, bool selected,
                                        Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 sz, Action onClick, float reserveRight = 0f)
        {
            var c = UiTheme.Status(status);
            var b = ListCard(parent, title, statusLine ?? UiTheme.StatusLabel(status), value, UiTheme.StatusIcon(status), selected ? UiTheme.Ink : c,
                             selected, anchor, pivot, pos, sz, onClick);
            var rt = (RectTransform)b.transform;
            if (!selected)
            {
                var sub = rt.Find("Sous-titre")?.GetComponent<TMP_Text>();
                if (sub != null) sub.color = c;
                if (ItemStatuses.Bucket(status) == StatusBucket.Done)
                {
                    var t = rt.Find("Titre")?.GetComponent<TMP_Text>();
                    if (t != null) t.color = UiTheme.TextSecondary;
                }
            }
            var titleT = rt.Find("Titre")?.GetComponent<TMP_Text>();
            var subT = rt.Find("Sous-titre")?.GetComponent<TMP_Text>();
            float h = sz.y;
            foreach (var t in new[] { titleT, subT })
                if (t != null && reserveRight > 0f) t.rectTransform.sizeDelta = new Vector2(t.rectTransform.sizeDelta.x - reserveRight, t.rectTransform.sizeDelta.y);
            // Même taille pour tous les titres et toutes les lignes d'état : retour à la ligne (deux lignes au plus) plutôt que
            // réduction ; la carte grandit de 24 px par ligne ajoutée.
            // 2026-12-14 : hauteurs MESURÉES (texte réel à la taille du réglage, 150 % compris) et non 24 px par ligne : la carte suit le texte,
            // rien ne déborde ni ne se chevauche (« 1. Revisión previa y viento » en ES à 150 %).
            float th = Measure(titleT, TextSize.Body), sh = Measure(subT, TextSize.Caption);
            if (th + sh + 16f > sz.y)
            {
                h = Mathf.Ceil((th + sh + 16f) / 8f) * 8f;
                rt.sizeDelta = new Vector2(sz.x, h);
                float top = h / 2f - 8f;
                Lay(titleT, top - th / 2f, th);
                Lay(subT, top - th - sh / 2f, sh);
            }
            var bar = UiKit.Box(rt, "Barre d'etat", selected ? UiTheme.Ink : c, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero,
                                new Vector2(UiTheme.AccentBar, h));
            bar.raycastTarget = false;
            return b;
        }

        /// <summary>Hauteur réelle (px) d'un texte de carte à sa taille de thème, sans réduction, trois lignes au plus (V33-LISIBILITE).</summary>
        static float Measure(TMP_Text t, TextSize size)
        {
            if (t == null) return 0f;
            if (string.IsNullOrEmpty(t.text)) return 24f;
            UiKit.Fixed(t, UiTheme.Size(size));
            // Retour client du 14/12/2026 : plus de « … » dans les listes ; le nom passe sur trois lignes au plus, la carte grandit.
            t.overflowMode = TextOverflowModes.Overflow;
            t.maxVisibleLines = 3;
            t.lineSpacing = -12f;
            t.rectTransform.sizeDelta = new Vector2(t.rectTransform.sizeDelta.x, 300f);
            t.ForceMeshUpdate();
            float h = Mathf.Max(24f, Mathf.Ceil(t.preferredHeight));
            t.rectTransform.sizeDelta = new Vector2(t.rectTransform.sizeDelta.x, h);
            return h;
        }

        static void Lay(TMP_Text t, float centerY, float height)
        {
            if (t == null) return;
            t.rectTransform.anchoredPosition = new Vector2(t.rectTransform.anchoredPosition.x, centerY);
            t.rectTransform.sizeDelta = new Vector2(t.rectTransform.sizeDelta.x, height);
        }

        /// <summary>Titre de groupe avec compteur à droite (« 3 / 7 faits ») : titre de section doré, compteur secondaire, filet.
        /// Renvoie la hauteur occupée (40 px : titre 32 + 8).</summary>
        public static float GroupHeader(Transform parent, string title, string counter, Vector2 pos, float width, Action<GameObject> created)
        {
            var t = Text(parent, "Groupe", title, TextSize.Heading, UiKit.TopLeft, UiKit.TopLeft, pos, new Vector2(width - 136f, 32f));
            // Titre long : deux lignes à la taille du titre de section (jamais réduit), le filet descend (V33-LISIBILITE).
            UiKit.Fixed(t, UiTheme.Size(TextSize.Heading));
            t.rectTransform.sizeDelta = new Vector2(width - 136f, 200f);
            t.ForceMeshUpdate();
            float th = t.textInfo != null && t.textInfo.lineCount > 1 ? 56f : 32f;
            t.rectTransform.sizeDelta = new Vector2(width - 136f, th);
            t.lineSpacing = -8f;
            created?.Invoke(t.gameObject);
            if (!string.IsNullOrEmpty(counter))
            {
                var n = Text(parent, "Compteur", counter, TextSize.Caption, UiKit.TopLeft, UiKit.TopLeft, new Vector2(pos.x + width - 136f, pos.y),
                             new Vector2(128f, 32f), TextAlignmentOptions.MidlineRight, UiTheme.TextSecondary);
                UiKit.Shrinkable(n, 0.7f);
                n.textWrappingMode = TextWrappingModes.NoWrap;   // « 0 / 23 hechos » sur une ligne à 150 % (2026-12-14)
                created?.Invoke(n.gameObject);
            }
            var rule = UiKit.Box(parent, "Filet", UiTheme.Rule, UiKit.TopLeft, UiKit.TopLeft, new Vector2(pos.x, pos.y - th), new Vector2(width, 1f), UiKit.Pixel);
            created?.Invoke(rule.gameObject);
            return th + UiTheme.Space.Tight;
        }

        /// <summary>Teinte d'une carte de liste, à la couleur voulue à l'écran (UiTheme.ForTint) : choisie = TabOn (encre
        /// lisible, 4,6:1), au repos = CardIdle, survol = CardHigh.</summary>
        public static void CardTint(Button b, bool selected)
        {
            if (b == null) return;
            if (selected) UiKit.Tint(b, UiTheme.ForTint(UiTheme.TabOn), UiTheme.ForTint(UiTheme.TabOnHigh), UiTheme.ForTint(UiTheme.SurfacePress));
            else UiKit.Tint(b, UiTheme.ForTint(UiTheme.CardIdle), UiTheme.ForTint(UiTheme.CardHigh), UiTheme.ForTint(UiTheme.CardPress));
        }

        /// <summary>Suit le focus d'un bouton pour son icône (voir FollowFocus).</summary>
        public sealed class IconFocus : MonoBehaviour, ISelectHandler, IDeselectHandler
        {
            public Image Icon;
            public Color Idle;

            public void OnSelect(BaseEventData e) { if (Icon != null) Icon.color = UiTheme.Ink; }
            public void OnDeselect(BaseEventData e) { if (Icon != null) Icon.color = Idle; }
        }

        /// <summary>Ligne de liste cliquable (lieu, leçon, article) ; `selected` la met en valeur.</summary>
        public static Button ListRow(Transform parent, string label, bool selected, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 sz,
                                     Action onClick)
        {
            var b = UiKit.Button(parent, label, UiTheme.Size(TextSize.Body), anchor, pivot, pos, sz, onClick, TextAlignmentOptions.MidlineLeft);
            ToggleStyle(b, selected);
            return b;
        }

        // ------------------------------------------------------------------ jauges et badges

        /// <summary>Jauge horizontale : piste sombre, remplissage coloré selon le ton (vario, énergie, freins).</summary>
        public sealed class Gauge
        {
            internal RectTransform _fill;
            internal Image _img;
            internal float _width;

            /// <summary>Remplit la jauge à `v` (0 à 1) dans la couleur du ton.</summary>
            public void Set(float v, Tone tone)
            {
                v = Mathf.Clamp01(v);
                if (_fill == null) return;
                _fill.sizeDelta = new Vector2(_width * v, _fill.sizeDelta.y);
                _img.color = UiTheme.ToneColor(tone);
            }
        }

        public static Gauge GaugeBar(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var track = UiKit.Box(parent, name, UiTheme.Inset, anchor, pivot, pos, size);
            var fill = UiKit.Box(track.transform, "Niveau", UiTheme.ToneInfo, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                                 Vector2.zero, size);
            return new Gauge { _fill = fill.rectTransform, _img = fill, _width = size.x };
        }

        /// <summary>Badge : petite pastille de texte (état, nouveau, verrouillé) teintée du ton.</summary>
        public static TextMeshProUGUI Badge(Transform parent, string name, string text, Tone tone, Vector2 anchor, Vector2 pivot,
                                            Vector2 pos, float width)
        {
            var c = UiTheme.ToneColor(tone);
            // Fond sombre et texte de ton : le distintif reste lisible sur une carte claire ou dorée (sélection).
            UiKit.Box(parent, name + " fond", new Color(0.04f, 0.05f, 0.06f, 0.9f), anchor, pivot, pos, new Vector2(width, 24f));
            return UiKit.Label(parent, name, text, UiTheme.Size(TextSize.Caption), c, TextAlignmentOptions.Center, anchor, pivot,
                               pos, new Vector2(width, 24f), false);
        }
    }

    /// <summary>Infobulle de touche : une touche (clavier) ou une pastille (manette) suivie de l'action.
    /// Le libellé suit le périphérique actif (Loc.PadMode) et la disposition du clavier ; il se relit au changement.</summary>
    public sealed class KeyHint : MonoBehaviour
    {
        const float CapW = 56f, CapH = 32f;
        /// <summary>Lettre de la commande (« e » pour décoller), libellée par Loc.KeyLabel ou Loc.PadLabel.</summary>
        public char Key;
        /// <summary>Clé strings.csv de l'action (« le texte après la touche »).</summary>
        public string ActionKey;

        TMP_Text _cap, _action;
        Image _capBg;

        public static KeyHint Create(Transform parent, string name, char key, string actionKey, Vector2 anchor, Vector2 pivot,
                                     Vector2 pos, float width)
        {
            var root = UiKit.Obj(parent, name, anchor, pivot, pos, new Vector2(width, UiTheme.TargetMin));
            var h = root.gameObject.AddComponent<KeyHint>();
            h.Key = key;
            h.ActionKey = actionKey;
            h._capBg = UiKit.Box(root, "Touche", UiTheme.KeyCap, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero,
                                 new Vector2(CapW, CapH));
            h._cap = UiKit.Label(root, "Libelle touche", "", UiTheme.Size(TextSize.Body), UiTheme.Ink, TextAlignmentOptions.Center,
                                 new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(CapW, CapH), false);
            UiKit.Shrinkable(h._cap, 0.7f);   // « Select + ← » tient dans la touche (réduit au besoin)
            h._action = UiKit.Label(root, "Action", "", UiTheme.Size(TextSize.Body), UiTheme.TextSecondary,
                                    TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                                    new Vector2(CapW + UiTheme.Space.Tight, 0f), new Vector2(Mathf.Max(16f, width - CapW - UiTheme.Space.Tight), CapH));
            // Abonnement explicite : en édition (captures, hors Play) OnEnable n'est pas appelé pour un composant ajouté par code.
            Loc.LanguageChanged -= h.Refresh;
            Loc.LanguageChanged += h.Refresh;
            Loc.DeviceChanged -= h.Refresh;
            Loc.DeviceChanged += h.Refresh;
            h.Refresh();
            return h;
        }

        void OnEnable()
        {
            Loc.LanguageChanged -= Refresh;
            Loc.LanguageChanged += Refresh;
            Loc.DeviceChanged -= Refresh;
            Loc.DeviceChanged += Refresh;
            Refresh();
        }

        void OnDisable()
        {
            Loc.LanguageChanged -= Refresh;
            Loc.DeviceChanged -= Refresh;
        }

        void OnDestroy()
        {
            Loc.LanguageChanged -= Refresh;
            Loc.DeviceChanged -= Refresh;
        }

        /// <summary>Relit le libellé de la touche (manette ou clavier) et le texte de l'action.</summary>
        public void Refresh()
        {
            if (_cap == null || _action == null) return;
            bool pad = Loc.PadMode;
            string cap = pad ? (Loc.PadLabel(Key) ?? Loc.KeyLabel(Key)) : Loc.KeyLabel(Key);
            UiKit.SetText(_cap, cap);
            // Clavier : touche claire ; manette : bouton doré (même forme, couleur de l'accent).
            _capBg.color = pad ? UiTheme.Focus : UiTheme.KeyCap;
            UiKit.SetText(_action, Loc.Get(ActionKey));
        }
    }
}
