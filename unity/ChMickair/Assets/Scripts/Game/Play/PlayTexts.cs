// Textes de l'interface : tables de traduction (StreamingAssets/i18n/strings.csv, voir ChMickair.Game.UI.Loc).
namespace ChMickair.Game.Play
{
    public static class PlayTexts
    {
        /// <summary>Texte pour une clé dans la langue courante ; la clé elle-même si elle est inconnue.</summary>
        public static string Get(string key) => ChMickair.Game.UI.Loc.Get(key);

        /// <summary>Texte formaté (%s, %d, %.1f, comme la version Godot).</summary>
        public static string F(string key, params object[] args) => ChMickair.Game.UI.Loc.F(key, args);
    }
}
