// Quand reconstruire l'interface ? Seulement si la taille du texte a changé depuis la dernière construction (retour client du
// 2026-12-14 : un curseur de Réglages remettait la page en haut parce que la taille mémorisée n'était jamais renseignée).
namespace ChMickair.Sim.Hud
{
    public static class TextScaleRebuild
    {
        /// <summary>Vrai seulement si la taille du texte courante diffère de celle de la dernière construction.</summary>
        public static bool Needed(int builtScale, int currentScale) => builtScale != currentScale;
    }

    /// <summary>Vue d'un menu à conserver quand l'interface est reconstruite : onglet, position de défilement de chaque zone et
    /// contrôle ayant le focus. Aucun changement de réglage ne doit la modifier (un curseur ne déplace jamais le défilement).</summary>
    public sealed class MenuViewMemory
    {
        readonly System.Collections.Generic.Dictionary<string, float> _scroll = new System.Collections.Generic.Dictionary<string, float>();
        public int Tab { get; private set; }
        public string Focus { get; private set; }

        public void Capture(int tab, string focus) { Tab = tab; Focus = focus; }
        /// <summary>Distance défilée (px depuis le haut) de la zone `zone`.</summary>
        public void SetScroll(string zone, float offsetPx) { _scroll[zone] = offsetPx < 0f ? 0f : offsetPx; }
        public bool TryGetScroll(string zone, out float offsetPx) => _scroll.TryGetValue(zone, out offsetPx);
        public int ZoneCount => _scroll.Count;
        public void Clear() { _scroll.Clear(); Focus = null; }

        /// <summary>Défilement (px depuis le haut) conservé quand le contenu change de hauteur : même distance, bornée.</summary>
        public static float KeepOffset(float offset, float contentH, float viewH)
        {
            float max = contentH - viewH;
            if (max < 0f) max = 0f;
            return offset < 0f ? 0f : offset > max ? max : offset;
        }

        /// <summary>Un réglage change : le défilement et le focus restent tels quels (toujours vrai ; la règle est testée).</summary>
        public static float AfterSettingChange(float scrollBefore) => scrollBefore;
    }
}
