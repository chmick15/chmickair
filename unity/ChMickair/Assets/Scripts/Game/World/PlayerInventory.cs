using System;
using System.IO;
using ChMickair.Sim;
using UnityEngine;

// Inventaire du joueur (sac, pièces, objets, drapeaux) : une seule instance Inventory, chargée depuis la sauvegarde
// (progress.json, même fichier que le Hike &amp; Fly) et partagée par le Hike &amp; Fly, la boutique, les menus, les
// pièces et récompenses de vol. Les réglages (GameSettings) restent statiques et enregistrés dans PlayerPrefs.
// Il n'y a qu'une région (la Vallée du Mickair) : aucun changement de scène, donc rien d'autre à conserver.
//
// Sauvegarde sûre (v19) : écriture atomique avec copie de secours, fichier illisible mis de côté et jamais écrasé
// (ChMickair.Sim.SaveFile). Export et import dans le dossier Documents/Ch'Mickair/Sauvegardes ; « Recommencer » archive
// la progression puis recharge la scène comme un premier lancement.
namespace ChMickair.Game
{
    public static class PlayerInventory
    {
        static Inventory _inventory;
        static bool _pendingReload;      // après « Recommencer » ou une importation : la scène va être rechargée, rien n'est écrit
        static bool _blocked;            // fichier illisible qu'on n'a pas pu mettre de côté : aucune écriture
        static LoadResult _load;

        /// <summary>Faux pendant les captures d'éditeur : l'inventaire n'écrit alors pas dans la sauvegarde du joueur.</summary>
        public static bool Persist = true;

        /// <summary>Dossier de la sauvegarde du joueur (progress.json, .bak, fichiers mis de côté, archives).</summary>
        public static string SaveDir => Application.persistentDataPath;

        /// <summary>Chemin de la sauvegarde (même fichier que le Hike &amp; Fly de la Vallée).</summary>
        public static string SavePath => Path.Combine(SaveDir, Inventory.SaveFileName);

        /// <summary>Dossier des copies exportées : Documents/Ch'Mickair/Sauvegardes (visible par le joueur).</summary>
        public static string ExportDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Ch'Mickair", "Sauvegardes");

        static bool? _firstLaunch;

        /// <summary>Vrai au premier lancement : aucune sauvegarde (accueil, météo calme, repère sur l'école). Lu une seule
        /// fois, avant la première écriture de la sauvegarde.</summary>
        public static bool FirstLaunch => _firstLaunch ??= !File.Exists(SavePath);

        static bool? _progressForTests;

        /// <summary>Une progression existe (fichier de sauvegarde présent) : « Continuer » de l'écran titre est actif (v20).
        /// Relu à chaque appel, pour que le titre suive les écritures faites pendant la session (retour au titre).</summary>
        public static bool HasProgress => _progressForTests ?? File.Exists(SavePath);

        /// <summary>Retour à l'écran titre (v20) : le premier lancement est relu depuis le disque, après la sauvegarde.</summary>
        public static void ForgetFirstLaunch() => _firstLaunch = null;

        static DateTime? _lastSaved;

        /// <summary>Date de la dernière écriture réussie de cette session, sinon date du fichier de sauvegarde ; null s'il n'y
        /// a aucun fichier (v21 : « Dernière sauvegarde » ne dit plus « aucune » quand une sauvegarde existe).</summary>
        public static DateTime? LastSaved
        {
            get
            {
                if (_lastSaved.HasValue) return _lastSaved;
                try
                {
                    if (File.Exists(SavePath)) return File.GetLastWriteTime(SavePath);
                }
                catch (Exception)
                {
                    // Dossier illisible : on ne sait pas la date, « aucune » est alors affiché.
                }
                return null;
            }
            private set => _lastSaved = value;
        }

        /// <summary>Message d'erreur de la dernière écriture ratée (vide si la dernière a réussi).</summary>
        public static string LastError { get; private set; } = "";

        /// <summary>Déclenché après chaque écriture réussie (indicateur « Sauvegardé »).</summary>
        public static event Action Saved;

        /// <summary>Déclenché quand une écriture échoue (le message est donné en argument).</summary>
        public static event Action<string> SaveFailed;

        /// <summary>Résultat du chargement (pour avertir le joueur d'une sauvegarde illisible). Chargé à la première lecture.</summary>
        public static LoadResult LoadResult
        {
            get { _ = Shared; return _load; }
        }

        /// <summary>Inventaire du joueur (chargé une fois depuis la sauvegarde).</summary>
        public static Inventory Shared
        {
            get
            {
                if (_inventory == null)
                {
                    _ = FirstLaunch;
                    try
                    {
                        _load = SaveFile.Load(SaveDir, DateTime.Now);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[Ch'Mickair] sauvegarde illisible : " + e.Message);
                        _load = new LoadResult { Status = LoadStatus.Blocked, Inventory = new Inventory() };
                    }
                    _blocked = _load.Status == LoadStatus.Blocked;
                    // Partie neuve après un fichier illisible : le premier lancement (accueil) revient.
                    if (_load.Status == LoadStatus.UnreadableFresh) _firstLaunch = true;
                    _inventory = _load.Inventory ?? new Inventory();
                    _pendingReload = false;
                    if (_load.Status == LoadStatus.RecoveredFromBackup || _load.Status == LoadStatus.UnreadableFresh || _load.Status == LoadStatus.Blocked)
                        Debug.LogWarning("[Ch'Mickair] sauvegarde illisible (" + _load.Status + ") : " + _load.SetAside);
                }
                return _inventory;
            }
        }

        /// <summary>Captures : un inventaire d'essai, sans écriture dans la sauvegarde du joueur.</summary>
        public static void UseForTests(Inventory inv, bool firstLaunch = false)
        {
            _inventory = inv;
            _firstLaunch = firstLaunch;
            _progressForTests = !firstLaunch;
            _pendingReload = false;
            Persist = false;
        }

        /// <summary>Écrit l'inventaire (après une perte ou un gain d'objet, avant de quitter la scène). Écriture atomique ;
        /// une écriture ratée est signalée (SaveFailed), jamais silencieuse.</summary>
        public static bool Save()
        {
            if (!Persist || _inventory == null || _pendingReload || _blocked) return false;
            if (!_inventory.CanPersist) return false;   // v34 : session en ligne, récompenses gelées : progress.json n'est jamais réécrit
            try
            {
                SaveFile.Write(SaveDir, _inventory.ToJson(), DateTime.Now);
                LastSaved = DateTime.Now;
                LastError = "";
                Saved?.Invoke();
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                Debug.LogWarning("[Ch'Mickair] sauvegarde impossible : " + e.Message);
                SaveFailed?.Invoke(e.Message);
                return false;
            }
        }

        /// <summary>Exporte la progression courante dans le dossier des exports ; renvoie le chemin de la copie.
        /// Lève une exception si l'écriture échoue (le message s'affiche).</summary>
        public static string Export()
        {
            _ = Shared;
            return SaveFile.Export(_inventory.ToJson(), ExportDir, DateTime.Now);
        }

        /// <summary>Copie d'export la plus récente (null s'il n'y en a aucune).</summary>
        public static string LatestExport() => SaveFile.LatestExport(ExportDir);

        /// <summary>Résumé et date d'une copie avant importation (pour la question de confirmation). Faux si illisible.</summary>
        public static bool PeekExport(string path, out SaveSummary summary, out DateTime date)
        {
            summary = default(SaveSummary);
            date = default(DateTime);
            try
            {
                if (!SaveFile.TryParse(File.ReadAllText(path), out var inv)) return false;
                summary = SaveFile.Summarize(inv);
                date = File.GetLastWriteTime(path);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Importe une copie (validée) : la progression actuelle devient la copie de secours. Le jeu doit ensuite
        /// recharger la scène (Reload). Lève une exception si la copie est refusée ; rien n'est alors remplacé.</summary>
        public static SaveSummary Import(string path)
        {
            var summary = SaveFile.Import(path, SaveDir, DateTime.Now);
            ForgetInMemory();
            return summary;
        }

        /// <summary>« Recommencer depuis le début » : la progression est archivée (pas supprimée), puis le jeu repart comme
        /// un premier lancement après rechargement de la scène. Les réglages (PlayerPrefs) ne bougent pas.</summary>
        public static string Restart()
        {
            string archived = SaveFile.Archive(SaveDir, DateTime.Now);
            ForgetInMemory();
            return archived;
        }

        /// <summary>Le fichier n'est plus l'état en mémoire : au prochain accès, l'inventaire est relu depuis le disque.</summary>
        static void ForgetInMemory()
        {
            _inventory = null;
            _firstLaunch = null;
            _pendingReload = true;
            LastSaved = null;
        }

        /// <summary>Captures : date de dernière sauvegarde affichée (sans écriture).</summary>
        public static void SetLastSavedForTests(DateTime at) => LastSaved = at;
    }
}
