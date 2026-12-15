using System;
using System.IO;
using ChMickair.Sim;
using UnityEngine;

// Disponibilité du service en ligne (chantier 3). Tant que Photon Fusion n'est pas importé (dossier `Assets/Photon/`, gitignoré :
// voir docs/fr/00-installation.md) ou que l'AppId est absent, « En ligne » reste désactivé avec une explication ; le mode « local
// factice » (relais en mémoire + pilotes fantômes) reste jouable pour les essais.
//
// ⚠️ `Assets/PhotonAppId.txt` est SECRET et ignoré par git : ce fichier ne s'ouvre jamais pour l'afficher ni le journaliser ;
// seul le transport Fusion (`FusionNetTransport`) appelle `ReadAppId`, au démarrage d'une session.
namespace ChMickair.Game.Net
{
    public static class OnlineAvailability
    {
        /// <summary>Fabrique du transport Fusion : posée au démarrage par `FusionRegistration` (assemblage `ChMickair.NetFusion`, compilé
        /// seulement quand le SDK est importé). Nulle : pas de Fusion dans ce projet.</summary>
        public static Func<INetTransport> FusionFactory;

        /// <summary>Vrai quand le SDK Photon Fusion est importé et que `FusionNetTransport` est compilé.</summary>
        public static bool FusionInstalled => FusionFactory != null;

        /// <summary>Un transport Fusion neuf (null sans SDK).</summary>
        public static INetTransport NewFusionTransport() => FusionFactory?.Invoke();

        /// <summary>Chemin de l'AppId (une ligne) : Assets/PhotonAppId.txt dans l'éditeur ; dans un build, le même fichier à côté des
        /// données du jeu (`ChMickair.app/Contents/PhotonAppId.txt` : copié après le build par `BuildMac`, voir 00-installation.md).</summary>
        public static string AppIdPath => Path.Combine(Application.dataPath, "PhotonAppId.txt");

        // WebGL : pas de système de fichiers ; l'AppId est lu dans StreamingAssets/PhotonAppId.txt (fichier gitignoré, posé par le build
        // WebGL) par une requête web faite au démarrage. Ailleurs : fichier à côté des données du jeu.
        static string _webAppId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void LoadWebAppId()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var req = UnityEngine.Networking.UnityWebRequest.Get(Path.Combine(Application.streamingAssetsPath, "PhotonAppId.txt"));
            req.SendWebRequest().completed += _ =>
            {
                if (req.result == UnityEngine.Networking.UnityWebRequest.Result.Success) _webAppId = req.downloadHandler.text.Trim();
                req.Dispose();
            };
#endif
        }

        /// <summary>L'AppId existe-t-il (fichier non vide) ? Ne lit pas la valeur à l'écran.</summary>
        public static bool HasAppId
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return !string.IsNullOrEmpty(_webAppId);
#else
                try
                {
                    var f = new FileInfo(AppIdPath);
                    return f.Exists && f.Length > 0;
                }
                catch (Exception) { return false; }
#endif
            }
        }

        /// <summary>Le service Photon est utilisable.</summary>
        public static bool RealServiceReady => FusionInstalled && HasAppId;

        /// <summary>Pourquoi « En ligne » est désactivé (clé de texte) ; vide s'il est disponible.</summary>
        public static string ExplainKey => !FusionInstalled ? "NET_UNAVAILABLE_FUSION" : !HasAppId ? "NET_UNAVAILABLE_APPID" : "";

        /// <summary>Valeur de l'AppId, pour le seul transport Fusion. Jamais affichée, jamais journalisée ; null si absente.</summary>
        public static string ReadAppId()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return string.IsNullOrEmpty(_webAppId) ? null : _webAppId;
#else
            try { return File.Exists(AppIdPath) ? File.ReadAllText(AppIdPath).Trim() : null; }
            catch (Exception) { return null; }
#endif
        }
    }
}
