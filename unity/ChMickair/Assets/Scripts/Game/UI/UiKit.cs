using System;
using System.Collections.Generic;
using System.Globalization;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Fabriques de l'interface (TextMesh Pro, police LiberationSans SDF) au style commun de Ch'Mickair
// (game/src/ui/ui_kit.gd) : panneaux sombres translucides arrondis, texte avec ombre, boutons sobres.
// Toute l'interface est construite par code, en coordonnées absolues dans un canevas de référence 1600×900.
// Navigation : souris, clavier (flèches, Entrée) et manette ; le cadre doré du focus ne s'affiche qu'au clavier
// ou à la manette (KeyboardNav), pour ne pas encombrer l'écran quand on clique.
namespace ChMickair.Game.UI
{
    public static class UiKit
    {
        // Couleurs : alias des tokens de la charte (UiTheme, valeurs dans ChMickair.Sim.Hud.BrandPalette). Une valeur = une ligne.
        public static readonly Color Ink = Kit.UiTheme.Ink;
        public static readonly Color Soft = Kit.UiTheme.TextPrimary;
        public static readonly Color Muted = Kit.UiTheme.TextMuted;   // AA prouvé (BrandPaletteTests)
        public static readonly Color Gold = Kit.UiTheme.Accent;   // un seul or (charte) : #FFDB73
        public static readonly Color Cyan = Kit.UiTheme.ToneObjective;
        public static readonly Color Warm = Kit.UiTheme.ToneAlert;
        public static readonly Color PanelColor = Kit.UiTheme.Panel;
        /// <summary>Bouton courant : valeurs À L'ÉCRAN (ardoise de la charte, image × teinte d'état), pour les fonds posés tels quels
        /// (touches du clavier virtuel). Un bouton du kit passe par `Tint` avec Kit.UiTheme.SurfaceIdle/High/Press : même rendu.</summary>
        public static readonly Color ButtonIdle = Kit.UiTheme.Shown(Kit.UiTheme.SurfaceIdle, Kit.UiTheme.SurfaceIdle);
        public static readonly Color ButtonHigh = Kit.UiTheme.Shown(Kit.UiTheme.SurfaceIdle, Kit.UiTheme.SurfaceHigh);
        public static readonly Color ButtonPress = Kit.UiTheme.Shown(Kit.UiTheme.SurfaceIdle, Kit.UiTheme.SurfacePress);
        /// <summary>Focus (v23) : fond doré clair, texte sombre, cadre doré : identique dans toutes les fenêtres
        /// (clavier, manette, et survol souris pour le fond « ButtonHigh »).</summary>
        public static readonly Color FocusFill = Kit.UiTheme.Focus;
        /// <summary>Bouton principal (Reprendre, Y aller) : l'action teal de la charte (valeur à l'écran).</summary>
        public static readonly Color PrimaryIdle = Kit.UiTheme.PrimaryIdle;
        public static readonly Color PrimaryHigh = Kit.UiTheme.PrimaryHigh;
        public static readonly Color PrimaryPress = Kit.UiTheme.PrimaryPress;
        /// <summary>Action qui quitte (Quitter le jeu, Oui) : brique discrète au repos, rouge au survol et au focus clavier.</summary>
        public static readonly Color DangerIdle = Kit.UiTheme.DangerIdle;
        public static readonly Color DangerHigh = Kit.UiTheme.DangerHigh;
        public static readonly Color DangerPress = Kit.UiTheme.DangerPress;
        /// <summary>Fond d'une carte de réglage ; encart sombre (bulletin) ; filet de séparation.</summary>
        public static readonly Color CardFill = new Color(1f, 1f, 1f, 0.08f);
        public static readonly Color InsetFill = Kit.UiTheme.Inset;
        public static readonly Color LineColor = Kit.UiTheme.Rule;
        public static readonly Color SwitchOn = Kit.UiTheme.AccentDeep;   // 10 % : l'accent or (plus de vert)
        public static readonly Color SwitchOff = Kit.UiTheme.SwitchOff;

        /// <summary>Coin haut gauche : ancre et pivot des éléments placés depuis le haut du panneau.</summary>
        public static readonly Vector2 TopLeft = new Vector2(0f, 1f);

        /// <summary>Vrai après une touche du clavier ou une manette ; faux après la souris.</summary>
        public static bool KeyboardNav;

        /// <summary>Champs de saisie (nom du pilote, code secret) : `TextEntry` vaut vrai tant qu'un de ces champs reçoit la frappe.</summary>
        static readonly List<TMP_InputField> InputFields = new List<TMP_InputField>();

        /// <summary>Enregistre un champ de saisie créé par l'interface (voir PilotCreation.MakeNameField).</summary>
        public static void RegisterField(TMP_InputField field)
        {
            if (field == null) return;
            InputFields.Add(field);
            VirtualKeyboard.Ensure();   // v33-2 : le clavier à l'écran existe dès qu'un champ de saisie existe
        }

        /// <summary>Champ de saisie qui a le focus (actif et enregistré), ou null. Lu par le clavier à l'écran.</summary>
        public static TMP_InputField FocusedField()
        {
            for (int i = InputFields.Count - 1; i >= 0; i--)
            {
                var f = InputFields[i];
                if (f == null) { InputFields.RemoveAt(i); continue; }
                if (f.isActiveAndEnabled && f.isFocused) return f;
            }
            return null;
        }

        /// <summary>v25.3 : vrai pendant la saisie d'un texte. Les touches du jeu ne réagissent alors pas (seule Échap
        /// passe, elle ferme le menu). Un champ désactivé (menu fermé) ne compte pas.</summary>
        public static bool TextEntry
        {
            get
            {
                for (int i = InputFields.Count - 1; i >= 0; i--)
                {
                    var f = InputFields[i];
                    if (f == null) { InputFields.RemoveAt(i); continue; }
                    if (f.isActiveAndEnabled && f.isFocused) return true;
                }
                return false;
            }
        }

        static EventSystem _events;
        /// <summary>Système d'événements (focus clavier) : celui de la scène quand le jeu ne tourne pas (captures).</summary>
        public static EventSystem Events
        {
            get
            {
                if (EventSystem.current != null) return EventSystem.current;
                if (_events == null) _events = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
                return _events;
            }
        }

        /// <summary>Chiffres à chasse fixe : le texte ne « saute » plus quand une valeur change.</summary>
        public const string MonoOpen = "<mspace=0.56em>";
        public const string MonoClose = "</mspace>";

        public static string Mono(string s) => MonoOpen + s + MonoClose;

        /// <summary>Largeur fixe d'une valeur : complète à gauche (espaces de la chasse d'un chiffre) jusqu'à
        /// `digits` chiffres. Un texte garde ainsi la même largeur quand le nombre change : rien ne bouge autour.</summary>
        public static string Num(string s, int digits)
        {
            int n = 0;
            if (s != null) foreach (char c in s) if (c >= '0' && c <= '9') n++;
            int pad = digits - n;
            // Chiffres tabulaires de la charte (Sora : chasse 0,676 em, TabularDigits) ; le bourrage a la même chasse.
            string em = BrandTokens.TabularEm.ToString("0.###", CultureInfo.InvariantCulture);
            string body = TabularDigits.Wrap(s ?? "");
            return pad <= 0 ? body : "<mspace=" + em + "em>" + new string(' ', pad) + "</mspace>" + body;
        }

        /// <summary>Signe toujours présent (« + » ou « − », même chasse) : « +0.0 » reste aussi large que « −0.1 ».</summary>
        public static string Sign(float v, string number) => (v < 0f ? "−" : "+") + number;

        /// <summary>Symbole (▲ ▼ ●…) dans une chasse fixe : le centrage ne fait plus varier la largeur.</summary>
        public static string Symbol(string s) => "<mspace=0.7em>" + s + "</mspace>";

        /// <summary>« 350 m » ou « 1.2 km » (comme la version Godot) ; « 1,2 km » en français et en espagnol (v19).</summary>
        public static string Km(float m) => m >= 1000f
            ? Num(ChMickair.Sim.TextFormat.Decimal(m / 1000f, 1, Loc.Code), 3) + " km"
            : Num(Math.Round(m).ToString("0", CultureInfo.InvariantCulture), 3) + " m";

        /// <summary>Nombre à `digits` décimales dans la langue courante (virgule en fr et es, point en en) : v19.</summary>
        public static string Dec(float v, int digits) => ChMickair.Sim.TextFormat.Decimal(v, digits, Loc.Code);

        /// <summary>« 01:05:09 » (heures:minutes:secondes, toujours deux chiffres par champ).</summary>
        public static string Duration(float seconds)
        {
            int s = (int)seconds;
            return (s / 3600).ToString("00", CultureInfo.InvariantCulture) + ":" + ((s / 60) % 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        static Sprite _rounded, _circle, _pixel, _vignette, _fade;

        /// <summary>Rectangle arrondi (9 tranches) : fond des panneaux et boutons.</summary>
        public static Sprite Rounded => _rounded != null ? _rounded : (_rounded = MakeRounded(40, (int)Kit.UiTheme.Radius));
        /// <summary>Disque plein.</summary>
        public static Sprite Circle => _circle != null ? _circle : (_circle = MakeCircle(64));
        /// <summary>Pixel blanc étiré : filets et barres sans arrondi.</summary>
        public static Sprite Pixel => _pixel != null ? _pixel : (_pixel = MakeFlat(4));
        /// <summary>Fond du menu : sombre au centre, plus opaque vers les bords (la vallée reste visible).</summary>
        public static Sprite Vignette => _vignette != null ? _vignette : (_vignette = MakeVignette(64, 36));
        /// <summary>Dégradé vertical (transparent en haut, opaque en bas) : signale qu'une liste continue.</summary>
        public static Sprite Fade => _fade != null ? _fade : (_fade = MakeFade(32));
        static readonly Dictionary<float, Sprite> Rings = new Dictionary<float, Sprite>();

        /// <summary>Anneau d'épaisseur donnée (fraction du rayon) ; remplissage radial pour les jauges.</summary>
        /// <summary>Pastille de coloris : la couleur réelle (pas l'état de bouton, qui l'assombrirait) ; le coloris choisi
        /// est entouré d'un contour clair épais, les autres restent tels quels.</summary>
        public static Button Swatch(Transform parent, Color c, bool selected, Action onClick, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var b = Button(parent, "", 14f, anchor, pivot, pos, size, onClick);
            var cb = b.colors;
            cb.normalColor = c;
            cb.highlightedColor = Color.Lerp(c, Color.white, 0.25f);
            cb.selectedColor = cb.highlightedColor;
            cb.pressedColor = Color.Lerp(c, Color.black, 0.2f);
            cb.disabledColor = c;
            cb.colorMultiplier = 1f;
            b.colors = cb;
            b.image.color = c;
            // Contour : un anneau blanc enfant, pas un Outline (qui reprendrait la couleur de la pastille).
            if (selected)
            {
                var ring = Box(b.transform, "Contour", new Color(1f, 1f, 1f, 0.95f), new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, Vector2.zero, RingOf(0.1f));
                Stretch(ring.rectTransform);
                ring.raycastTarget = false;
            }
            return b;
        }

        public static Sprite RingOf(float thickness)
        {
            // v32 : un sprite mis en cache peut être détruit par Unity (déchargement des ressources à un changement de scène) ;
            // il faut alors le refaire, sinon l'anneau s'affiche avec un sprite invalide (disque plein et gris).
            if (!Rings.TryGetValue(thickness, out var sp) || sp == null || sp.texture == null)
            {
                sp = MakeRing(128, thickness);
                Rings[thickness] = sp;
            }
            return sp;
        }

        // ------------------------------------------------------------------
        // Placement (ancres égales : position absolue)
        // ------------------------------------------------------------------

        /// <summary>Rectangle de référence (centre du canevas à l'origine) : repère de la grille de 8 px (lot V33).</summary>
        static Rect RefRect => new Rect(-UiGrid.RefWidth / 2f, -UiGrid.RefHeight / 2f, UiGrid.RefWidth, UiGrid.RefHeight);

        /// <summary>Rectangle absolu d'un élément, en px de référence, à partir de la chaîne de parents (le canevas vaut la référence).</summary>
        static Rect AbsoluteRect(RectTransform rt)
        {
            var p = rt.parent as RectTransform;
            Rect P = p == null ? RefRect : AbsoluteRect(p);
            float x0, x1, y0, y1;
            if (rt.anchorMin.x != rt.anchorMax.x) { x0 = P.x + rt.anchorMin.x * P.width + rt.offsetMin.x; x1 = P.x + rt.anchorMax.x * P.width + rt.offsetMax.x; }
            else { x0 = P.x + rt.anchorMin.x * P.width + rt.anchoredPosition.x - rt.pivot.x * rt.sizeDelta.x; x1 = x0 + rt.sizeDelta.x; }
            if (rt.anchorMin.y != rt.anchorMax.y) { y0 = P.y + rt.anchorMin.y * P.height + rt.offsetMin.y; y1 = P.y + rt.anchorMax.y * P.height + rt.offsetMax.y; }
            else { y0 = P.y + rt.anchorMin.y * P.height + rt.anchoredPosition.y - rt.pivot.y * rt.sizeDelta.y; y1 = y0 + rt.sizeDelta.y; }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        /// <summary>Pose un élément sur la grille de 8 px (lot V33) : ses bords absolus (gauche, droite, bas, haut) sont
        /// arrondis au pas de 8 dans le repère de référence, quelle que soit la position du parent. Un filet de 4 px au
        /// plus garde son épaisseur.</summary>
        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            var parent = rt.parent as RectTransform;
            Rect P = parent == null ? RefRect : AbsoluteRect(parent);
            float bx = P.x + anchor.x * P.width, by = P.y + anchor.y * P.height;   // point d'ancrage absolu
            UiGrid.SnapSpan(bx + pos.x - pivot.x * size.x, size.x, out float left, out float w);
            UiGrid.SnapSpan(by + pos.y - pivot.y * size.y, size.y, out float bottom, out float h);
            rt.anchoredPosition = new Vector2(left - bx + pivot.x * w, bottom - by + pivot.y * h);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Déplace un élément à ancres fixes en le reposant sur la grille de 8 px (lot V33). Un élément étiré
        /// (ancres distinctes) garde sa position telle quelle.</summary>
        public static void Move(RectTransform rt, Vector2 pos)
        {
            if (rt == null) return;
            if (rt.anchorMin != rt.anchorMax) { rt.anchoredPosition = pos; return; }
            Place(rt, rt.anchorMin, rt.pivot, pos, rt.sizeDelta);
        }

        /// <summary>Change la taille d'un élément à ancres fixes, arrondie à la grille (lot V33) ; voir Move.</summary>
        public static void Resize(RectTransform rt, Vector2 size)
        {
            if (rt == null) return;
            if (rt.anchorMin != rt.anchorMax) { rt.sizeDelta = size; return; }
            Place(rt, rt.anchorMin, rt.pivot, rt.anchoredPosition, size);
        }

        /// <summary>Repose sur la grille, parents d'abord, tous les éléments à ancres fixes d'un arbre (lot V33). À appeler
        /// quand un écran est construit ou ouvert : un enfant posé avant son parent (ou un parent redimensionné après) sort
        /// de la grille, et cette passe le ramène. Les éléments tournés ou mis à l'échelle (décor) sont laissés tels quels.</summary>
        public static void SnapTree(Transform root)
        {
            if (root == null) return;
            for (int i = 0; i < root.childCount; i++)
            {
                var rt = root.GetChild(i) as RectTransform;
                if (rt == null) continue;
                if (rt.localRotation != Quaternion.identity || rt.localScale != Vector3.one) continue;
                if (rt.anchorMin == rt.anchorMax) Place(rt, rt.anchorMin, rt.pivot, rt.anchoredPosition, rt.sizeDelta);
                SnapTree(rt);
            }
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static RectTransform Obj(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            Place(rt, anchor, pivot, pos, size);
            return rt;
        }

        // ------------------------------------------------------------------
        // Éléments
        // ------------------------------------------------------------------

        public static Image Box(Transform parent, string name, Color c, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Sprite sprite = null)
        {
            var rt = Obj(parent, name, anchor, pivot, pos, size);
            var im = rt.gameObject.AddComponent<Image>();
            im.color = c;
            im.raycastTarget = false;
            if (sprite == null) sprite = Rounded;
            im.sprite = sprite;
            im.type = sprite == Rounded ? Image.Type.Sliced : Image.Type.Simple;
            return im;
        }

        /// <summary>Panneau sombre translucide arrondi (fond des menus et des instruments).</summary>
        public static Image Panel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, float alpha = 0.9f)
        {
            var c = PanelColor;
            return Box(parent, name, new Color(c.r, c.g, c.b, alpha), anchor, pivot, pos, size);
        }

        static TMP_FontAsset _font;
        /// <summary>Police de l'interface (charte graphique) : Sora (SIL OFL 1.1, SDF, taille 90, marge 9, atlas 2048 dynamique),
        /// gras réel « Sora Bold UI SDF », repli LiberationSans UI SDF pour les glyphes absents (flèches, grec, ●○…), créées par
        /// TmpSetup.CreateSoraFont. Repli si l'asset manque : LiberationSans, puis la police par défaut de TextMesh Pro.</summary>
        public static TMP_FontAsset Font => _font != null ? _font : (_font = Resources.Load<TMP_FontAsset>("Sora UI SDF")
                                                                                ?? Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans UI SDF")
                                                                                ?? TMP_Settings.defaultFontAsset);

        public static TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color color,
                                            TextAlignmentOptions align, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 sz, bool shadow = true)
        {
            var rt = Obj(parent, name, anchor, pivot, pos, sz);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = Font;
            t.color = color;
            t.alignment = align;
            t.text = text ?? "";
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.margin = Vector4.zero;
            Track(t, size);   // après le retour à la ligne : le mode de base est celui de la ligne
            if (shadow) AddShadow(t.gameObject);
            return t;
        }

        /// <summary>Texte à retours à la ligne (paragraphes, bulletin) ; hauteur libre.</summary>
        public static TextMeshProUGUI Paragraph(Transform parent, string name, float size, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, float width)
        {
            var t = Label(parent, name, "", size, color, TextAlignmentOptions.TopLeft, anchor, pivot, pos, new Vector2(width, 40), false);
            t.textWrappingMode = TextWrappingModes.Normal;
            Rebase(t);
            t.raycastTarget = false;
            t.lineSpacing = 4f;   // interligne ≥ 1,15 (v20, dyslexie) : l'ancien −6 serrait les lignes
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        // ------------------------------------------------------------------
        // Taille du texte (v20) : chaque texte garde sa taille de base ; le facteur (100, 125, 150 %) s'applique à tous,
        // au moment de la création comme en direct (ApplyTextScale). Corps et consignes : jamais sous 16 px canevas.
        // ------------------------------------------------------------------

        sealed class SizedText { public TMP_Text T; public float Base; public TextWrappingModes Wrap; public float Floor = 1f; public float ShrinkMin; public bool Line; public bool ShrinkOneLine; }
        static readonly List<SizedText> Sized = new List<SizedText>();

        /// <summary>Taille de police d'une taille de base, avec le minimum et le facteur du réglage.</summary>
        public static float Fs(float size) => AccessRules.FontSize(size, GameSettings.TextScale);

        /// <summary>v20 (zéro défaut à 125 et 150 %) : au-delà de 100 %, chaque texte se réduit pour tenir dans son cadre
        /// (ajustement automatique, de 60 % à 100 % de la taille du réglage) et passe à la ligne au lieu de déborder.
        /// À 100 % : taille et retour à la ligne d'origine, rien ne change.</summary>
        static void Track(TMP_Text t, float size)
        {
            if (Sized.Count > 4000) Sized.RemoveAll(e => e.T == null);
            var e = new SizedText { T = t, Base = size, Wrap = t.textWrappingMode };
            Sized.Add(e);
            Fit(e);
        }

        static void Fit(SizedText e)
        {
            var t = e.T;
            float full = Fs(e.Base);
            if (e.Line)
            {
                // V33-RETRY-POSE : texte d'une ligne mesuré par sa mise en page (pastille d'invite) : jamais de retour à la ligne
                // ni d'ajustement automatique (à 125-150 %, le retour à la ligne dans un cadre à largeur préférée l'effaçait).
                t.enableAutoSizing = false;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.fontSize = full;
                return;
            }
            if (e.ShrinkMin > 0f)
            {
                // v24 : sous-ligne de bouton, réduite pour tenir dans son cadre à tous les réglages (même à 100 %), à la ligne si besoin.
                t.enableAutoSizing = true;
                t.fontSizeMax = full;
                t.fontSizeMin = full * e.ShrinkMin;
                t.textWrappingMode = TextWrappingModes.Normal;
                if (e.ShrinkOneLine)
                {
                    // Une ligne réduite si elle tient à la taille minimale ; sinon deux lignes (jamais de débordement).
                    float avail = t.rectTransform.rect.width - t.margin.x - t.margin.z;
                    t.enableAutoSizing = false;
                    t.fontSize = full;
                    float atMin = t.GetPreferredValues(t.text, float.PositiveInfinity, float.PositiveInfinity).x * e.ShrinkMin;
                    t.enableAutoSizing = true;
                    if (avail <= 0f || atMin <= avail) t.textWrappingMode = TextWrappingModes.NoWrap;
                }
                return;
            }
            if (GameSettings.TextScale > 1.001f)
            {
                t.enableAutoSizing = true;
                t.fontSizeMax = full;
                // Jamais plus petit qu'à 100 % : agrandir le texte ne doit pas le rendre moins lisible (le retour à la
                // ligne et les zones défilantes absorbent le surplus).
                t.fontSizeMin = Mathf.Min(full, Mathf.Max(full * 0.6f, AccessRules.FontSize(e.Base, 1f) * e.Floor));
                t.textWrappingMode = TextWrappingModes.Normal;
            }
            else
            {
                t.enableAutoSizing = false;
                t.textWrappingMode = e.Wrap;
                t.fontSize = full;
            }
        }

        /// <summary>Réajuste un texte suivi après un changement de contenu (valeur d'un sélecteur : une ou deux lignes).</summary>
        public static void Refit(TMP_Text t)
        {
            foreach (var e in Sized)
                if (e.T == t) { Fit(e); return; }
        }

        /// <summary>Retient le mode de retour à la ligne voulu à 100 % (après une modification faite par la page).</summary>
        public static void Rebase(TMP_Text t)
        {
            foreach (var e in Sized)
                if (e.T == t) { e.Wrap = t.textWrappingMode; Fit(e); return; }
        }

        /// <summary>Change la taille de base d'un texte existant (la page passe une valeur propre à son mode).</summary>
        public static void SetBaseSize(TMP_Text t, float size)
        {
            if (t == null) return;
            foreach (var e in Sized)
                if (e.T == t) { if (!Mathf.Approximately(e.Base, size)) { e.Base = size; Fit(e); } return; }
            Track(t, size);
        }

        /// <summary>Texte qui se réduit davantage pour tenir (v22, GPS et carte à 125-150 %) : son plancher descend à `floor` fois
        /// la taille de 100 % (au lieu de 100 %). Le texte reste dans son cadre, sans coupure.</summary>
        public static void SetFloor(TMP_Text t, float floor)
        {
            if (t == null) return;
            foreach (var e in Sized)
                if (e.T == t) { e.Floor = floor; Fit(e); return; }
            Track(t, 16f);
            Sized[Sized.Count - 1].Floor = floor;
            Fit(Sized[Sized.Count - 1]);
        }

        /// <summary>Texte qui se réduit pour tenir dans son cadre à tous les réglages, 100 % compris (v24, sous-ligne du bouton
        /// « Continuer ») : sa taille descend jusqu'à `minFactor` fois la taille du réglage, puis il passe à la ligne
        /// (`oneLine` : jamais de retour à la ligne, valeur d'un sélecteur).</summary>
        public static void Shrinkable(TMP_Text t, float minFactor, bool oneLine = false)
        {
            if (t == null) return;
            foreach (var e in Sized)
                if (e.T == t) { e.ShrinkMin = minFactor; e.ShrinkOneLine = oneLine; Fit(e); return; }
            Track(t, 16f);
            Sized[Sized.Count - 1].ShrinkMin = minFactor;
            Sized[Sized.Count - 1].ShrinkOneLine = oneLine;
            Fit(Sized[Sized.Count - 1]);
        }

        /// <summary>V33-RETRY-POSE : texte d'une ligne dont le cadre suit la taille préférée (pastilles d'invite) : il suit le
        /// réglage « Taille du texte » sans jamais passer à la ligne ni se réduire.</summary>
        public static void OneLine(TMP_Text t, float size)
        {
            if (t == null) return;
            foreach (var e in Sized)
                if (e.T == t) { e.Base = size; e.Line = true; Fit(e); return; }
            Track(t, size);
            Sized[Sized.Count - 1].Line = true;
            Fit(Sized[Sized.Count - 1]);
        }

        /// <summary>Texte à taille fixe (v22) : sort de l'ajustement automatique, sa taille est celle du réglage au moment de
        /// l'appel. Deux textes d'une même ligne gardent ainsi la même taille (libellé et valeur de la fiche).</summary>
        public static void Fixed(TMP_Text t, float size)
        {
            if (t == null) return;
            Sized.RemoveAll(e => e.T == t);
            t.enableAutoSizing = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.fontSize = Fs(size);
        }

        /// <summary>Réapplique le facteur à tous les textes de l'interface (réglage « Taille du texte »).</summary>
        public static void ApplyTextScale()
        {
            Sized.RemoveAll(e => e.T == null);
            foreach (var e in Sized) Fit(e);
            SyncBackings(true);
        }

        /// <summary>Couleur d'un état (approche, check-list) : palette standard (le mode daltonien a été retiré, recette du 23/12/2026).</summary>
        public static Color StatusColor(AccessRules.Status s)
        {
            AccessRules.StatusColor(s, false, out var r, out var g, out var b);
            return new Color(r, g, b, 1f);
        }

        // ------------------------------------------------------------------
        // Fond sombre derrière un texte d'interface (v20, contraste) : une plaque arrondie translucide suit le texte
        // (taille du texte, longueur). Elle est créée juste avant le texte (dessous) et recalée par SyncBackings.
        // ------------------------------------------------------------------

        public static readonly Color BackingColor = Kit.UiTheme.Backing;

        sealed class Backing { public TextMeshProUGUI Text; public Image Bg; public float PadX, PadY; public bool Dirty = true; public string Last = null; public float LastFs = -1f; public Vector2 LastBox; public Vector2 LastPos; }
        static readonly List<Backing> Backings = new List<Backing>();

        /// <summary>Texte sur fond sombre : même signature que Label. Le fond suit le texte à chaque image (SyncBackings).</summary>
        public static TextMeshProUGUI Backed(Transform parent, string name, string text, float size, Color color,
                                             TextAlignmentOptions align, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 sz, bool shadow = true)
        {
            var bg = Box(parent, name + "Fond", BackingColor, anchor, pivot, pos, sz);
            bg.raycastTarget = false;
            var t = Label(parent, name, text, size, color, align, anchor, pivot, pos, sz, shadow);
            Backings.Add(new Backing { Text = t, Bg = bg, PadX = Kit.UiTheme.BackingPadX, PadY = Kit.UiTheme.BackingPadY });
            return t;
        }

        /// <summary>Fond d'un texte créé par Backed (v27) : pour lui donner un cadre (Outline) ou une teinte. Null si aucun.</summary>
        public static Image BackingOf(TMP_Text t)
        {
            foreach (var b in Backings) if (b.Text == t) return b.Bg;
            return null;
        }

        /// <summary>Recale les fonds sur leur texte (position, taille selon le texte). `all` : recalcule les tailles.</summary>
        public static void SyncBackings(bool all = false)
        {
            for (int i = Backings.Count - 1; i >= 0; i--)
            {
                var b = Backings[i];
                if (b.Text == null || b.Bg == null) { Backings.RemoveAt(i); continue; }
                var t = b.Text;
                var lr = (RectTransform)t.transform;
                string txt = t.text ?? "";
                bool show = t.gameObject.activeInHierarchy && txt.Length > 0 && t.color.a > 0.02f;   // un message en fondu : fond en fondu aussi
                if (b.Bg.gameObject.activeSelf != show) b.Bg.gameObject.SetActive(show);
                if (!show) continue;
                // v25.4 : un déplacement du texte (position) recale aussi le fond, pas seulement sa taille.
                if (all || b.Dirty || txt != b.Last || !Mathf.Approximately(t.fontSize, b.LastFs) || b.LastBox != lr.sizeDelta || b.LastPos != lr.anchoredPosition)
                {
                    b.Dirty = false;
                    b.Last = txt;
                    b.LastFs = t.fontSize;
                    b.LastBox = lr.sizeDelta;
                    b.LastPos = lr.anchoredPosition;
                    bool wrap = t.textWrappingMode != TextWrappingModes.NoWrap;
                    var pref = t.GetPreferredValues(txt, wrap ? lr.sizeDelta.x : Mathf.Infinity, Mathf.Infinity);
                    float tw = wrap ? Mathf.Min(pref.x, lr.sizeDelta.x) : pref.x, th = pref.y;
                    b.Bg.rectTransform.sizeDelta = new Vector2(tw + 2f * b.PadX, th + 2f * b.PadY);
                    b.Bg.rectTransform.pivot = new Vector2(0f, 0f);
                    // Position : le texte occupe la place de son alignement dans la boîte du libellé.
                    var pos = lr.anchoredPosition;
                    var pv = lr.pivot;
                    float left = pos.x - pv.x * lr.sizeDelta.x, right = left + lr.sizeDelta.x;
                    float bottom = pos.y - pv.y * lr.sizeDelta.y, top = bottom + lr.sizeDelta.y;
                    var a = t.alignment;
                    float x0 = IsLeft(a) ? left : IsRight(a) ? right - tw : (left + right) * 0.5f - tw * 0.5f;
                    float y0 = IsTop(a) ? top - th : IsBottom(a) ? bottom : (top + bottom) * 0.5f - th * 0.5f;
                    b.Bg.rectTransform.anchorMin = lr.anchorMin;
                    b.Bg.rectTransform.anchorMax = lr.anchorMax;
                    b.Bg.rectTransform.anchoredPosition = new Vector2(x0 - b.PadX, y0 - b.PadY);
                }
            }
        }

        static bool IsLeft(TextAlignmentOptions a) => a == TextAlignmentOptions.Left || a == TextAlignmentOptions.TopLeft || a == TextAlignmentOptions.MidlineLeft || a == TextAlignmentOptions.BottomLeft;
        static bool IsRight(TextAlignmentOptions a) => a == TextAlignmentOptions.Right || a == TextAlignmentOptions.TopRight || a == TextAlignmentOptions.MidlineRight || a == TextAlignmentOptions.BottomRight;
        static bool IsTop(TextAlignmentOptions a) => a == TextAlignmentOptions.Top || a == TextAlignmentOptions.TopLeft || a == TextAlignmentOptions.TopRight;
        static bool IsBottom(TextAlignmentOptions a) => a == TextAlignmentOptions.Bottom || a == TextAlignmentOptions.BottomLeft || a == TextAlignmentOptions.BottomRight;

        /// <summary>Ombre portée du texte : TextMesh Pro la dessine dans le matériau (underlay), pas par Shadow
        /// (le composant Shadow de l'UGUI déforme les glyphes des petits corps).</summary>
        public static void AddShadow(GameObject go)
        {
            var t = go.GetComponent<TMP_Text>();
            if (t == null) return;
            ShadowOn(t.fontSharedMaterial);
            // Le gras réel (Sora Bold, table des graisses) a son propre matériau : même ombre.
            var bold = t.font != null && t.font.fontWeightTable != null && t.font.fontWeightTable.Length > 7 ? t.font.fontWeightTable[7].regularTypeface : null;
            if (bold != null) ShadowOn(bold.material);
        }

        static void ShadowOn(Material m)
        {
            if (m == null) return;
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor(ShaderUtilities.ID_UnderlayColor, Kit.UiTheme.TextShadow);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, Kit.UiTheme.TextShadowOffset);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -Kit.UiTheme.TextShadowOffset);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, Kit.UiTheme.TextShadowDilate);
        }

        public static void SetText(TMP_Text t, string s)
        {
            if (t != null && t.text != s) t.text = s;
        }

        /// <summary>Couleurs d'un bouton : repos, survol (et sélection clavier), appui. Le repos est explicite :
        /// sans cela, Unity repeint le bouton en blanc au premier changement d'état.</summary>
        public static void Tint(Button b, Color idle, Color high, Color press)
        {
            var colors = b.colors;
            colors.normalColor = idle;
            colors.highlightedColor = high;
            colors.pressedColor = press;
            colors.selectedColor = FocusFill;   // v23 : l'élément qui a le focus est doré, quel que soit le style du bouton
            colors.disabledColor = Color.white;   // bloc 3 : le fond désactivé est posé par DisabledStyle (lisible), pas par une teinte
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0f;   // v23 : changement de couleur immédiat (focus clavier net, captures identiques au jeu)
            b.colors = colors;
            // v24 : un bouton qui a le focus garde sa couleur dorée (et son texte sombre) même si on le repeint (changement de langue).
            var focus = b.GetComponent<FocusLabel>();
            if (b.targetGraphic != null) b.targetGraphic.color = focus != null && focus.IsOn ? FocusFill : idle;
            var ds = b.GetComponent<DisabledStyle>() ?? b.gameObject.AddComponent<DisabledStyle>();
            ds.Owner = b;
            ds.Reapply();
        }

        /// <summary>Bouton désactivé lisible (bloc 3) : fond ardoise éteinte et libellé clair à 85 % (AA), au lieu d'une teinte grise
        /// multipliée (un bouton principal teal devenait un teal sombre sous une encre illisible). Surveille `interactable` du bouton
        /// lui-même (le groupe de la fenêtre, lui, n'éteint pas l'apparence : les dialogues gardent leurs boutons).</summary>
        public sealed class DisabledStyle : MonoBehaviour
        {
            public Button Owner;
            bool _off;
            TMP_Text[] _texts = Array.Empty<TMP_Text>();
            Color[] _saved = Array.Empty<Color>();

            void LateUpdate() { if (Owner != null && Owner.interactable == _off) Reapply(); }

            public void Reapply()
            {
                if (Owner == null) return;
                bool off = !Owner.interactable;
                if (off == _off && !off) return;
                var g = Owner.targetGraphic;
                if (off)
                {
                    if (!_off)
                    {
                        _texts = Array.FindAll(Owner.GetComponentsInChildren<TMP_Text>(true), t => t.GetComponent<KeepColor>() == null);
                        _saved = new Color[_texts.Length];
                        for (int i = 0; i < _texts.Length; i++) _saved[i] = _texts[i].color;
                    }
                    _off = true;
                    if (g != null) g.color = Kit.UiTheme.DisabledFill;
                    for (int i = 0; i < _texts.Length; i++) if (_texts[i] != null) _texts[i].color = Kit.UiTheme.DisabledText;
                }
                else if (_off)
                {
                    _off = false;
                    var focus = Owner.GetComponent<FocusLabel>();
                    if (g != null) g.color = focus != null && focus.IsOn ? FocusFill : Owner.colors.normalColor;
                    for (int i = 0; i < _texts.Length; i++) if (_texts[i] != null) _texts[i].color = _saved[i];
                }
            }
        }

        /// <summary>Active ou désactive un bouton ET applique tout de suite son apparence désactivée (sans attendre une image :
        /// les captures d'éditeur ne font pas tourner LateUpdate).</summary>
        public static void SetInteractable(Button b, bool on)
        {
            if (b == null) return;
            b.interactable = on;
            var ds = b.GetComponent<DisabledStyle>();
            if (ds != null) ds.Reapply();
        }

        /// <summary>Dégradé doux d'un fond sombre (bloc 3), SANS texture : le bas du maillage est assombri (BrandPalette.GradientBottom).
        /// Les fonds clairs (focus or, onglet choisi, bouton principal : texte encre) restent à plat, pour que les contrastes prouvés
        /// (encre sur or, 4,6:1) ne baissent jamais ; un fond translucide (carte de réglage) s'éclaircit seulement en haut.</summary>
        [RequireComponent(typeof(Graphic))]
        public sealed class SoftGradientFx : BaseMeshEffect
        {
            readonly List<UIVertex> _v = new List<UIVertex>();
            public override void ModifyMesh(VertexHelper vh)
            {
                if (!IsActive() || graphic == null) return;
                var c = graphic.color;
                float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                bool translucent = c.a < 0.5f;
                if (!translucent && lum > 0.45f) return;
                var r = graphic.rectTransform.rect;
                if (r.height < 1f) return;
                vh.GetUIVertexStream(_v);
                float bottom = (float)BrandPalette.GradientBottom;
                for (int i = 0; i < _v.Count; i++)
                {
                    var v = _v[i];
                    float t = Mathf.Clamp01(Mathf.InverseLerp(r.yMax, r.yMin, v.position.y));
                    float k = Mathf.Lerp(1f, translucent ? bottom * 0.6f : bottom, t);
                    if (translucent) v.color.a = (byte)(v.color.a * k);
                    else { v.color.r = (byte)(v.color.r * k); v.color.g = (byte)(v.color.g * k); v.color.b = (byte)(v.color.b * k); }
                    _v[i] = v;
                }
                vh.Clear();
                vh.AddUIVertexTriangleStream(_v);
            }
        }

        /// <summary>Ajoute le dégradé doux à un fond (avant FocusFrame : le contour de focus ne reçoit pas le dégradé).</summary>
        public static void Soften(Graphic g)
        {
            if (g != null && g.GetComponent<SoftGradientFx>() == null) g.gameObject.AddComponent<SoftGradientFx>();
        }

        /// <summary>Bouton sobre : fond arrondi, texte centré, survol, sélection clavier (cadre doré) et clic.</summary>
        public static Button Button(Transform parent, string label, float size, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 sz, Action onClick, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var rt = Obj(parent, "Bouton " + label, anchor, pivot, pos, sz);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Rounded;
            img.type = Image.Type.Sliced;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            Tint(btn, Kit.UiTheme.SurfaceIdle, Kit.UiTheme.SurfaceHigh, Kit.UiTheme.SurfacePress);
            Soften(img);
            FocusFrame.Add(img, btn);
            btn.onClick.AddListener(() => onClick?.Invoke());
            var t = Label(rt, "Texte", label, size, Soft, align, Vector2.zero, Vector2.zero, Vector2.zero, sz, true);
            Stretch((RectTransform)t.transform);
            if (align == TextAlignmentOptions.Left || align == TextAlignmentOptions.TopLeft || align == TextAlignmentOptions.MidlineLeft)
            {
                t.margin = new Vector4(12f, 0f, 6f, 0f);
            }
            rt.gameObject.AddComponent<FocusLabel>();
            return btn;
        }

        /// <summary>Marque un texte qui garde sa couleur quand son bouton a le focus (pastille d'état sur fond sombre).</summary>
        public sealed class KeepColor : MonoBehaviour { }

        /// <summary>Le focus (clavier, manette ou sélection) rend le fond doré et les textes du bouton sombres (v23).
        /// Réversible : chaque couleur d'origine est gardée et rendue au départ du focus.</summary>
        public sealed class FocusLabel : MonoBehaviour, ISelectHandler, IDeselectHandler
        {
            TMP_Text[] _texts = Array.Empty<TMP_Text>();
            Color[] _saved = Array.Empty<Color>();
            bool _on;
            /// <summary>Couleur de repos du fond (rendue quand le focus part, si le focus a été mis à la main).</summary>
            public Color IdleFill;
            public bool IsOn => _on;

            public void OnSelect(BaseEventData e) => SetOn(true);
            public void OnDeselect(BaseEventData e) => SetOn(false);

            public void SetOn(bool on)
            {
                if (on == _on) return;
                _on = on;
                // Fond posé tout de suite (les fondus de couleur ne tournent pas pendant les captures d'éditeur).
                var sel = GetComponent<Selectable>();
                if (sel != null && sel.targetGraphic != null) sel.targetGraphic.color = on ? FocusFill : sel.colors.normalColor;
                if (on)
                {
                    // V33-LISIBILITE : une pastille d'état (fond sombre propre) garde sa couleur au focus (KeepColor).
                    _texts = Array.FindAll(GetComponentsInChildren<TMP_Text>(true), t => t.GetComponent<KeepColor>() == null);
                    _saved = new Color[_texts.Length];
                    for (int i = 0; i < _texts.Length; i++)
                    {
                        _saved[i] = _texts[i].color;
                        _texts[i].color = Ink;
                    }
                }
                else
                {
                    for (int i = 0; i < _texts.Length; i++)
                        if (_texts[i] != null) _texts[i].color = _saved[i];
                }
            }
        }

        /// <summary>Met le focus d'un bouton à la main (menus sans EventSystem, p. ex. « Au sol ») : même rendu que la
        /// sélection clavier (fond doré, texte sombre, cadre doré).</summary>
        public static void SetFocus(Button b, bool on)
        {
            if (b == null) return;
            var fl = b.GetComponent<FocusLabel>();
            if (fl == null) return;
            var colors = b.colors;
            if (!fl.IsOn) fl.IdleFill = colors.normalColor;   // hors focus, la couleur de repos est la couleur courante
            fl.SetOn(on);
            var frame = b.targetGraphic != null ? b.targetGraphic.GetComponent<FocusFrame>() : null;
            if (frame != null) frame.Forced = on;
            colors.normalColor = on ? FocusFill : fl.IdleFill;
            b.colors = colors;
            if (b.targetGraphic != null) b.targetGraphic.color = colors.normalColor;
        }

        /// <summary>Bouton principal (action à retenir, comme « Reprendre ») : même forme, couleur de montagne.</summary>
        public static Button PrimaryButton(Transform parent, string label, float size, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 sz, Action onClick)
        {
            var b = Button(parent, label, size, anchor, pivot, pos, sz, onClick);
            Kit.Widgets.Style(b, Kit.Role.Primary);   // teal (action), texte encre (palette 60 / 30 / 10)
            return b;
        }

        /// <summary>Interrupteur ou case : ligne cliquable (fond arrondi), libellé à gauche, bascule à droite.</summary>
        public sealed class Check
        {
            public Button Button;
            public Image Box, Mark;     // Box : piste de l'interrupteur ; Mark : bouton qui glisse
            public TextMeshProUGUI Text;
            /// <summary>V33-LISIBILITE : « Oui » / « Non » écrit à gauche de l'interrupteur (la couleur n'est jamais seule).</summary>
            public TextMeshProUGUI State;
            public bool On;
        }

        /// <summary>Largeur de l'interrupteur (menus plus grands, retour client du 14/12/2026).</summary>
        const float SwitchW = 60f;

        /// <summary>Ligne à bascule de hauteur `height` (40 par défaut) : survol, focus et clic sur toute la ligne.</summary>
        public static Check ToggleRow(Transform parent, string label, float size, Vector2 pos, float width, bool on, Action<bool> onChange, float height = 40f)
        {
            var c = new Check { On = on };
            var row = Obj(parent, "Case " + label, TopLeft, TopLeft, pos, new Vector2(width, height));
            var bg = row.gameObject.AddComponent<Image>();
            bg.sprite = Rounded;
            bg.type = Image.Type.Sliced;
            bg.color = CardFill;
            var btn = row.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            Tint(btn, CardFill, new Color(1f, 1f, 1f, 0.13f), new Color(1f, 1f, 1f, 0.2f));
            Soften(bg);
            FocusFrame.Add(bg, btn);
            c.Button = btn;
            c.Text = Label(row, "Libelle", label, size, Soft, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(width - 164f, height - 8f));
            c.State = Label(row, "Etat", "", size, Soft, TextAlignmentOptions.MidlineRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                            new Vector2(-84f, 0f), new Vector2(56f, height - 8f));
            // v25.3 : le focus dore la ligne ; son libellé passe au texte sombre (même règle que les boutons).
            row.gameObject.AddComponent<FocusLabel>();
            c.Box = Box(row, "Interrupteur", SwitchOff, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(SwitchW, 32f), Rounded);
            c.Mark = Box(c.Box.transform, "Bouton", Soft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(24f, 24f), Circle);
            Refresh(c);
            btn.onClick.AddListener(() =>
            {
                c.On = !c.On;
                Refresh(c);
                onChange?.Invoke(c.On);
            });
            return c;
        }

        public static void Refresh(Check c)
        {
            if (c == null || c.Box == null) return;
            c.Box.color = c.On ? SwitchOn : SwitchOff;
            if (c.Mark != null) c.Mark.rectTransform.anchoredPosition = new Vector2(c.On ? SwitchW - 28f : 4f, 0f);
            if (c.State != null) SetText(c.State, Loc.Get(c.On ? "V33L_ON" : "V33L_OFF"));
        }

        /// <summary>Curseur horizontal 0..1 : la piste reçoit les clics et les glissements ; les flèches gauche et
        /// droite le déplacent quand il a le focus.</summary>
        public sealed class Slider01 : Selectable, IDragHandler, IBeginDragHandler, IEndDragHandler, IInitializePotentialDragHandler
        {
            public RectTransform Track;
            public RectTransform Fill;
            public RectTransform Knob;
            public Action<float> Changed;
            public float Value;

            public void Set(float v)
            {
                Value = Mathf.Clamp01(v);
                if (Track == null) return;
                float w = Track.rect.width;
                if (Fill != null) Fill.sizeDelta = new Vector2(w * Value, Fill.sizeDelta.y);
                if (Knob != null) Knob.anchoredPosition = new Vector2(w * Value, 0f);
            }

            public override void OnPointerDown(PointerEventData e)
            {
                base.OnPointerDown(e);
                Drag(e);
            }

            public void OnDrag(PointerEventData e) => Drag(e);

            // 2026-12-14 : le curseur consomme tout le geste. Sans ces gestionnaires vides, le début de glissement remontait jusqu'au
            // ScrollRect de la page (parent) qui pouvait faire défiler la page pendant qu'on règle une valeur.
            public void OnInitializePotentialDrag(PointerEventData e) { e.useDragThreshold = false; }
            public void OnBeginDrag(PointerEventData e) { }
            public void OnEndDrag(PointerEventData e) { }

            public override void OnMove(AxisEventData e)
            {
                if (IsActive() && IsInteractable() && (e.moveDir == MoveDirection.Left || e.moveDir == MoveDirection.Right))
                {
                    Set(Value + (e.moveDir == MoveDirection.Right ? 0.05f : -0.05f));
                    Changed?.Invoke(Value);
                    return;
                }
                base.OnMove(e);
            }

            void Drag(PointerEventData e)
            {
                if (Track == null) return;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Track, e.position, e.pressEventCamera, out var p)) return;
                float f = Mathf.InverseLerp(Track.rect.xMin, Track.rect.xMax, p.x);
                Set(f);
                Changed?.Invoke(Value);
            }
        }

        public static Slider01 Slider(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, float value, Action<float> onChange)
        {
            var root = Obj(parent, "Curseur", anchor, pivot, pos, size);
            var s = root.gameObject.AddComponent<Slider01>();
            s.transition = Selectable.Transition.None;
            var track = Box(root, "Piste", Kit.UiTheme.Track, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(size.x, 10f));
            track.raycastTarget = true;
            var fill = Box(track.transform, "Niveau", Kit.UiTheme.Accent, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 10f));
            var knob = Box(root, "Curseur", Soft, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 32f), Rounded);
            FocusFrame.Add(knob, s);
            s.Track = track.rectTransform;
            s.Fill = fill.rectTransform;
            s.Knob = knob.rectTransform;
            s.Changed = onChange;
            s.Value = value;
            s.Set(value);
            return s;
        }

        /// <summary>Barre de défilement verticale (sans bouton) : suit le ScrollRect qui la référence.</summary>
        public static Scrollbar VScrollbar(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var track = Box(parent, name, Kit.UiTheme.ScrollTrack, anchor, pivot, pos, size);
            track.raycastTarget = true;
            var handle = Box(track.transform, "Curseur", Kit.UiTheme.ScrollHandle, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(size.x, size.y * 0.3f));
            handle.raycastTarget = true;
            // La hauteur du curseur vient des ancres (Scrollbar) : une hauteur propre s'y AJOUTAIT (curseur dépassant sa piste de 30 %).
            handle.rectTransform.sizeDelta = new Vector2(size.x, 0f);
            var sb = track.gameObject.AddComponent<Scrollbar>();
            sb.transition = Selectable.Transition.None;
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = handle.rectTransform;
            sb.targetGraphic = handle;
            sb.size = 0.3f;
            sb.value = 1f;
            FocusFrame.Add(handle, sb);
            return sb;
        }

        /// <summary>Zone qui reçoit les clics (carte) et renvoie la position locale du clic.</summary>
        public sealed class Clickable : MonoBehaviour, IPointerClickHandler
        {
            public Action<Vector2> Clicked;

            public void OnPointerClick(PointerEventData e)
            {
                var rt = (RectTransform)transform;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var p))
                    Clicked?.Invoke(p);
            }
        }

        // ------------------------------------------------------------------
        // Liste déroulante (sélecteur) : bouton, puis liste superposée (clavier : flèches, Entrée)
        // ------------------------------------------------------------------

        public sealed class Picker
        {
            public Button Button;
            public TextMeshProUGUI Caption;
            public int Selected;
            public string[] Options;
            readonly RectTransform _parent;
            readonly Vector2 _pos;
            readonly float _width;
            readonly Action<int> _onPick;
            RectTransform _list;
            Selectable[] _items = new Selectable[0];

            public Picker(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, float width, string[] options, int selected, Action<int> onPick)
            {
                Options = options;
                Selected = Mathf.Clamp(selected, 0, options.Length - 1);
                _parent = (RectTransform)parent;
                _pos = pos;
                _width = width;
                _onPick = onPick;
                Button = UiKit.Button(parent, "", 18f, anchor, pivot, pos, new Vector2(width, 40f), Toggle, TextAlignmentOptions.MidlineLeft);
                Caption = Button.GetComponentInChildren<TextMeshProUGUI>();
                Caption.margin = new Vector4(14f, 0f, 34f, 0f);
                Caption.text = options[Selected];
                // Charte (Sora, ~10 % plus large que LiberationSans) : la valeur se réduit jusqu'à 78 % (18 → 14) à tous les
                // réglages, sur une ligne, au lieu de déborder sur la flèche (« Todos los niveles ▼ »).
                Shrinkable(Caption, 0.62f, true);
                var arrow = Label(Button.transform, "Fleche", "▼", 16f, Muted, TextAlignmentOptions.MidlineRight, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(width, 40f), false);
                Stretch((RectTransform)arrow.transform);
                arrow.margin = new Vector4(0f, 0f, 12f, 0f);
            }

            /// <summary>Remplace les options (langue, préréglages…) ; la liste sera reconstruite à l'ouverture.</summary>
            public void SetOptions(string[] options, int selected)
            {
                // Rien n'a changé : on ne touche à rien (la liste ouverte et le focus restent, pas de reconstruction).
                if (options != null && options.Length > 0 && Options != null && Options.Length == options.Length
                    && System.Linq.Enumerable.SequenceEqual(Options, options) && Selected == Mathf.Clamp(selected, 0, Options.Length - 1)) return;
                if (options != null && options.Length > 0) Options = options;
                Selected = Mathf.Clamp(selected, 0, Options.Length - 1);
                Caption.text = Options[Selected];
                Refit(Caption);
                if (_list != null)
                {
                    UnityEngine.Object.Destroy(_list.gameObject);
                    _list = null;
                    _items = new Selectable[0];
                }
            }

            /// <summary>Liste ouverte à l'écran (une seule à la fois : ouvrir une liste ferme l'autre), ou null.</summary>
            static Picker _openOne;
            public static bool AnyOpen => _openOne != null && _openOne.IsOpen;
            public bool IsOpen => _list != null && _list.gameObject.activeInHierarchy;

            /// <summary>Échap (ou B) avec une liste ouverte : ferme la liste, pas le menu. Vrai si l'appui est consommé.</summary>
            public static bool ConsumeCancel()
            {
                if (!AnyOpen) return false;
                var p = _openOne;
                p.Close();
                Events?.SetSelectedGameObject(p.Button.gameObject);
                return true;
            }

            void Toggle()
            {
                if (IsOpen) { Close(); return; }
                Open();
            }

            void Open()
            {
                if (_openOne != null && _openOne != this) _openOne.Close();
                if (_list == null) Build();
                _openOne = this;
                _list.gameObject.SetActive(true);
                _list.SetAsLastSibling();
                PlaceList();
                MarkCurrent();
                var es = Events;
                if (es != null && _items.Length > Selected) es.SetSelectedGameObject(_items[Selected].gameObject);
            }

            internal void Close()
            {
                if (_list != null) _list.gameObject.SetActive(false);
                if (_openOne == this) _openOne = null;
            }

            /// <summary>Recette du 23/12/2026 : la liste était coupée par la zone défilante (musique : une seule piste visible) et débordait du
            /// menu. Elle a maintenant son propre canevas, au-dessus de tout, s'ouvre du côté où il y a la place, et défile si elle est longue.</summary>
            void PlaceList()
            {
                var root = Button.GetComponentInParent<Canvas>();
                root = root != null ? root.rootCanvas : null;
                var own = _list.GetComponent<Canvas>();
                own.overrideSorting = true;
                own.sortingOrder = (root != null ? root.sortingOrder : 0) + 40;
                float full = RowH * Options.Length + 12f, below = full, above = 0f;
                var btn = (RectTransform)Button.transform;
                float btnTop = _pos.y, btnH = btn.rect.height;
                if (root != null && root.transform is RectTransform rr && rr.rect.height > 1f)
                {
                    btn.GetWorldCorners(_corners);
                    float k = Mathf.Max(1e-4f, Mathf.Abs(btn.lossyScale.y / Mathf.Max(1e-6f, Mathf.Abs(rr.lossyScale.y))));   // canevas → repère du menu
                    float yb = rr.InverseTransformPoint(_corners[0]).y, yt = rr.InverseTransformPoint(_corners[1]).y;
                    below = (yb - rr.rect.yMin - 10f) / k;
                    above = (rr.rect.yMax - yt - 10f) / k;
                }
                bool down = below >= Mathf.Min(full, 5f * RowH + 12f) || below >= above;
                float h = Mathf.Max(RowH + 12f, Mathf.Min(full, (down ? below : above) - 4f));
                _list.sizeDelta = new Vector2(_width, h);
                _list.anchoredPosition = new Vector2(_pos.x, down ? btnTop - btnH - 4f : btnTop + 4f + h);
                float max = Mathf.Max(0f, full - h);
                float wanted = RowH * (Selected + 0.5f) - h * 0.5f;
                _content.anchoredPosition = new Vector2(0f, Mathf.Clamp(wanted, 0f, max));
            }

            const float RowH = 40f;
            static readonly Vector3[] _corners = new Vector3[4];
            RectTransform _content;

            /// <summary>Referme la liste quand on clique ailleurs, quand le focus part, ou quand le menu se ferme.</summary>
            sealed class ListGuard : MonoBehaviour
            {
                public Picker Owner;
                int _frames;
                void OnEnable() => _frames = 0;
                void OnDisable() { if (_openOne == Owner) _openOne = null; }
                void LateUpdate()
                {
                    if (Owner == null || _openOne != Owner) { gameObject.SetActive(false); return; }   // réapparue avec son menu : fermée
                    if (_frames++ < 2) return;
                    var m = UnityEngine.InputSystem.Mouse.current;
                    if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame))
                    {
                        var at = m.position.ReadValue();
                        if (!RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, at)
                            && !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)Owner.Button.transform, at)) { Owner.Close(); return; }
                    }
                    var es = Events;
                    var sel = es != null ? es.currentSelectedGameObject : null;
                    if (sel != null && KeyboardNav && sel != Owner.Button.gameObject && !sel.transform.IsChildOf(transform)) Owner.Close();
                }
            }

            /// <summary>Option en cours en or, les autres en blanc.</summary>
            void MarkCurrent()
            {
                for (int i = 0; i < _items.Length; i++)
                {
                    var t = _items[i].GetComponentInChildren<TextMeshProUGUI>();
                    if (t != null) t.color = i == Selected ? Gold : Soft;
                }
            }

            void Build()
            {
                float h = RowH * Options.Length + 12f;
                _list = Obj(_parent, "Liste", TopLeft, TopLeft, _pos + new Vector2(0f, -44f), new Vector2(_width, h));
                _list.gameObject.AddComponent<Canvas>();
                _list.gameObject.AddComponent<GraphicRaycaster>();
                _list.gameObject.AddComponent<ListGuard>().Owner = this;
                var bg = Box(_list, "Fond", new Color(0.04f, 0.06f, 0.07f, 0.98f), new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(_width, h));
                Stretch(bg.rectTransform);
                bg.raycastTarget = true;
                var view = Obj(_list, "Zone", TopLeft, TopLeft, Vector2.zero, Vector2.zero);
                Stretch(view);
                view.gameObject.AddComponent<RectMask2D>();
                _content = Obj(view, "Options", TopLeft, TopLeft, Vector2.zero, new Vector2(_width, h));
                var sr = _list.gameObject.AddComponent<ScrollRect>();
                sr.viewport = view;
                sr.content = _content;
                sr.horizontal = false;
                sr.movementType = ScrollRect.MovementType.Clamped;
                sr.scrollSensitivity = 30f;
                _items = new Selectable[Options.Length];
                for (int i = 0; i < Options.Length; i++)
                {
                    int idx = i;
                    _items[i] = UiKit.Button(_content, Options[i], 18f, TopLeft, TopLeft, new Vector2(6f, -6f - RowH * i), new Vector2(_width - 12f, 36f), () =>
                    {
                        Selected = idx;
                        Caption.text = Options[idx];
                        Refit(Caption);
                        Close();
                        var es = Events;
                        if (es != null) es.SetSelectedGameObject(Button.gameObject);
                        _onPick?.Invoke(idx);
                    }, TextAlignmentOptions.MidlineLeft);
                    var text = _items[i].GetComponentInChildren<TextMeshProUGUI>();
                    if (text != null) Shrinkable(text, 0.7f, true);   // un nom long se réduit, il ne sort plus de sa ligne
                    AddScrollFollow(_items[i], sr);
                }
                Column(_items, Button);
                MarkCurrent();
                _list.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------
        // Focus, défilement et navigation (clavier et manette)
        // ------------------------------------------------------------------

        /// <summary>Cadre doré autour d'un élément sélectionné, visible seulement au clavier ou à la manette.
        /// Le cadre est un Outline sur le graphique du focus ; `Owner` donne l'élément sélectionné.</summary>
        public sealed class FocusFrame : MonoBehaviour
        {
            static readonly List<FocusFrame> All = new List<FocusFrame>();
            public Selectable Owner;
            /// <summary>Focus mis à la main (SetFocus), sans sélection de l'EventSystem.</summary>
            public bool Forced;
            Outline _outline;

            public static FocusFrame Add(Graphic g, Selectable owner)
            {
                var f = g.gameObject.AddComponent<FocusFrame>();
                f.Owner = owner;
                f.Init();
                All.Add(f);
                return f;
            }

            // Initialisation explicite (et non dans Awake : l'éditeur ne l'appelle pas toujours pour les composants ajoutés par code).
            void Init()
            {
                if (_outline != null) return;
                _outline = gameObject.GetComponent<Outline>() ?? gameObject.AddComponent<Outline>();
                _outline.effectColor = new Color(1f, 1f, 1f, BrandTokens.FocusAlpha);   // v23 : contour clair autour du fond doré
                _outline.effectDistance = new Vector2(Kit.UiTheme.FocusWidth, -Kit.UiTheme.FocusWidth);
                _outline.useGraphicAlpha = false;
                _outline.enabled = false;
            }

            /// <summary>Met à jour tous les cadres : appelé par les menus à chaque image (la boucle Update
            /// ne tourne pas pendant les captures d'éditeur).</summary>
            public static void SyncAll()
            {
                for (int i = All.Count - 1; i >= 0; i--)
                {
                    if (All[i] == null) All.RemoveAt(i);
                    else All[i].Sync();
                }
            }

            void OnDestroy() => All.Remove(this);

            void Update() => Sync();

            void Sync()
            {
                if (_outline == null) Init();
                bool on = KeyboardNav && Owner != null && (Forced || (Events != null
                          && Events.currentSelectedGameObject == Owner.gameObject));
                if (_outline.enabled != on) _outline.enabled = on;
            }
        }

        /// <summary>Met à jour une fois la sélection clavier d'un élément (onglet : sa page s'affiche).</summary>
        public sealed class SelectNotifier : MonoBehaviour, ISelectHandler
        {
            public Action Selected;
            public void OnSelect(BaseEventData e) => Selected?.Invoke();
        }

        /// <summary>Fait défiler un ScrollRect pour que l'élément sélectionné au clavier reste visible.</summary>
        public sealed class ScrollFollow : MonoBehaviour, ISelectHandler
        {
            public ScrollRect Scroll;

            // Le défilement ne suit que le clavier et la manette : une sélection due à la souris (clic, glissement d'un curseur)
            // ne déplace JAMAIS la page (exigence du client, 2026-12-14).
            public void OnSelect(BaseEventData e)
            {
                if (!ChMickair.Sim.Hud.MenuNavigation.ShouldRevealOnSelect(KeyboardNav, PointerActive())) return;
                Reveal();
            }

            static bool PointerActive()
            {
                var m = UnityEngine.InputSystem.Mouse.current;
                return m != null && (m.leftButton.isPressed || m.leftButton.wasPressedThisFrame || m.leftButton.wasReleasedThisFrame);
            }

            void Reveal()
            {
                var sr = Scroll;
                if (sr == null || sr.content == null) return;
                var content = sr.content;
                var item = (RectTransform)transform;
                float vh = sr.viewport != null ? sr.viewport.rect.height : ((RectTransform)sr.transform).rect.height;
                float maxScroll = Mathf.Max(0f, content.rect.height - vh);
                // Contenu ancré en haut : y = 0 au bord haut ; la distance descendue est −y.
                var b = RectTransformUtility.CalculateRelativeRectTransformBounds(content, item);
                float top = -b.max.y, bottom = -b.min.y;
                float s = content.anchoredPosition.y;
                if (top < s) s = top;
                else if (bottom > s + vh) s = bottom - vh;
                s = Mathf.Clamp(s, 0f, maxScroll);
                content.anchoredPosition = new Vector2(content.anchoredPosition.x, s);
            }
        }

        public static void AddScrollFollow(Selectable item, ScrollRect sr)
        {
            var f = item.gameObject.AddComponent<ScrollFollow>();
            f.Scroll = sr;
        }

        /// <summary>Relie un élément à ses voisins (navigation explicite : flèches et manette).</summary>
        public static void Link(Selectable s, Selectable up = null, Selectable down = null, Selectable left = null, Selectable right = null)
        {
            s.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
        }

        /// <summary>Colonne d'éléments : haut et bas du premier et du dernier (flèches verticales).</summary>
        public static void Column(IList<Selectable> items, Selectable above)
        {
            for (int i = 0; i < items.Count; i++)
                Link(items[i], i == 0 ? above : items[i - 1], i + 1 < items.Count ? items[i + 1] : null, null, null);
        }

        /// <summary>Voisins horizontaux : a à gauche de b (flèches gauche et droite), sans toucher au reste.</summary>
        public static void LinkSide(Selectable a, Selectable b)
        {
            var na = a.navigation;
            na.mode = Navigation.Mode.Explicit;
            na.selectOnRight = b;
            a.navigation = na;
            var nb = b.navigation;
            nb.mode = Navigation.Mode.Explicit;
            nb.selectOnLeft = a;
            b.navigation = nb;
        }

        // ------------------------------------------------------------------
        // Mise en page des sous-écrans
        // ------------------------------------------------------------------

        /// <summary>Titre de section : libellé doré, filet fin dessous (y = haut du titre).</summary>
        public static TextMeshProUGUI Heading(Transform parent, string text, Vector2 pos, float width, Color color)
        {
            var t = Label(parent, "Titre de section", text, 16f, color, TextAlignmentOptions.MidlineLeft, TopLeft, TopLeft, pos, new Vector2(width, 22f));
            Box(parent, "Filet de section", LineColor, TopLeft, TopLeft, pos + new Vector2(0f, -27f), new Vector2(width, 1f), Pixel);
            return t;
        }

        // ------------------------------------------------------------------
        // Sprites générés (aucun fichier image)
        // ------------------------------------------------------------------

        static Sprite MakeFlat(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeFade(int h)
        {
            var tex = new Texture2D(2, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[2 * h];
            for (int y = 0; y < h; y++)
            {
                // Ligne 0 = bas de la texture : opaque en bas, transparent en haut.
                byte a = (byte)(255f * (1f - y / (float)(h - 1)));
                px[y * 2] = px[y * 2 + 1] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 2, h), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeVignette(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f;
                    float v = (y + 0.5f) / h * 2f - 1f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(u * u * 0.8f + v * v * 1.2f) / 1.3f);
                    float a = Mathf.Lerp(0.5f, 0.92f, Mathf.SmoothStep(0.05f, 0.9f, d));
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeRounded(int n, int radius)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            float r = radius;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, n - r - 0.5f);
                    float cy = Mathf.Clamp(y + 0.5f, r, n - r - 0.5f);
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    float a = Mathf.Clamp01(r + 0.5f - d);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                                 new Vector4(radius, radius, radius, radius));
        }

        static Sprite MakeCircle(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            float c = n * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                    float a = Mathf.Clamp01(c - d + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeRing(int n, float thickness)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            float c = n * 0.5f;
            float inner = c * (1f - thickness * 2f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                    float outer = Mathf.Clamp01(c - d + 0.5f);
                    float inn = Mathf.Clamp01(d - inner + 0.5f);
                    float a = Mathf.Min(outer, inn);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
