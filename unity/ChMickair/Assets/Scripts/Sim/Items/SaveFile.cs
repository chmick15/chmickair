using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

// Sauvegarde sûre de la progression (v19, recommandations 1 à 5 des tests v18). Pur : seul System.IO, pas de moteur.
//
// Fichiers, dans le dossier de sauvegarde du joueur (Application.persistentDataPath) :
//   progress.json                  la progression (écrite à chaque sauvegarde) ;
//   progress.json.bak              la version valide précédente ;
//   progress.json.tmp              écriture en cours : remplacée d'un coup (File.Move), jamais lue au chargement ;
//   progress.corrompu-<date>.json  un fichier illisible, mis de côté et JAMAIS écrasé ;
//   progress.archive-<date>.json   la progression archivée par « Recommencer depuis le début » (pas supprimée).
// Exports : un dossier à part (Documents/Ch'Mickair/Sauvegardes), progress-export-<date>.json.
//
// Règles : une écriture ne remplace jamais un fichier qu'on n'a pas pu lire (il est d'abord mis de côté) ; le chargement
// d'un fichier illisible le met de côté, charge la copie de secours si elle est valide, sinon repart de zéro en le
// signalant. Une importation n'est acceptée qu'après validation complète.
namespace ChMickair.Sim
{
    /// <summary>Issue du chargement de la sauvegarde.</summary>
    public enum LoadStatus
    {
        /// <summary>Aucun fichier : premier lancement.</summary>
        Fresh,
        /// <summary>Fichier lu sans problème.</summary>
        Loaded,
        /// <summary>Fichier illisible : la copie de secours a été chargée (et réécrite dans progress.json).</summary>
        RecoveredFromBackup,
        /// <summary>Fichier illisible et pas de copie valide : partie neuve ; le fichier illisible est gardé à part.</summary>
        UnreadableFresh,
        /// <summary>Fichier illisible qu'on n'a pas pu mettre de côté (droits, verrou) : aucune écriture tant que ce n'est pas réglé.</summary>
        Blocked,
    }

    public struct LoadResult
    {
        public LoadStatus Status;
        public Inventory Inventory;
        /// <summary>Nom du fichier illisible mis de côté (vide si aucun).</summary>
        public string SetAside;
        /// <summary>Date d'écriture de la copie de secours chargée (RecoveredFromBackup).</summary>
        public DateTime BackupDate;
    }

    /// <summary>Résumé de ce qu'efface « Recommencer depuis le début » (et de ce qu'une copie contient).</summary>
    public struct SaveSummary
    {
        public int Coins, Articles, Licences;
        /// <summary>Nom du pilote (v22), pour le titre « Continuer · <nom> · … ».</summary>
        public string PilotName;
    }

    public static class SaveFile
    {
        public const string FileName = "progress.json";
        public const string BackupName = "progress.json.bak";
        public const string TempName = "progress.json.tmp";
        public const string ExportPrefix = "progress-export-";

        /// <summary>Horodatage des noms de fichiers (aaaa-mm-jj_hhmmss, culture invariante, sans caractères gênants).</summary>
        public static string Stamp(DateTime when) => when.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);

        /// <summary>Lit une sauvegarde : vrai si c'est une progression complète (JSON objet, version et contenu lisibles).
        /// Aucune modification de l'inventaire fourni : la lecture se fait dans un inventaire neuf.</summary>
        public static bool TryParse(string json, out Inventory inventory)
        {
            inventory = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                var dict = MiniJson.Parse(json) as Dictionary<string, object>;
                // Une progression contient au moins une de ces clés (les anciennes versions n'ont pas toutes « version »).
                if (dict == null || !(dict.ContainsKey("version") || dict.ContainsKey("coins") || dict.ContainsKey("items")
                                      || dict.ContainsKey("flags"))) return false;
                var inv = new Inventory();
                inv.FromDict(dict);
                inventory = inv;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Charge la progression du dossier `dir`. Le fichier illisible est mis de côté avant tout (jamais écrasé).
        /// `now` : horodatage des noms mis de côté (injecté pour les tests).</summary>
        public static LoadResult Load(string dir, DateTime now)
        {
            string path = Path.Combine(dir, FileName);
            string bak = Path.Combine(dir, BackupName);
            var result = new LoadResult { Status = LoadStatus.Fresh, Inventory = new Inventory() };
            if (!File.Exists(path)) return result;

            string text;
            try { text = File.ReadAllText(path); }
            catch (IOException) { result.Status = LoadStatus.Blocked; return result; }
            catch (UnauthorizedAccessException) { result.Status = LoadStatus.Blocked; return result; }

            if (TryParse(text, out var inv))
            {
                result.Status = LoadStatus.Loaded;
                result.Inventory = inv;
                return result;
            }

            // Illisible : mis de côté sous un nouveau nom (le fichier n'est ni lu à nouveau ni écrasé).
            string set = UniqueName(dir, "progress.corrompu-" + Stamp(now), ".json");
            try { File.Move(path, set); }
            catch (IOException) { result.Status = LoadStatus.Blocked; return result; }
            catch (UnauthorizedAccessException) { result.Status = LoadStatus.Blocked; return result; }
            result.SetAside = Path.GetFileName(set);

            if (File.Exists(bak))
            {
                string backupText = null;
                try { backupText = File.ReadAllText(bak); } catch (IOException) { }
                if (backupText != null && TryParse(backupText, out var fromBackup))
                {
                    // La copie de secours devient la progression, réécrite proprement (elle reste aussi en .bak).
                    try { WriteAtomic(dir, backupText, now, keepPrevious: false); }
                    catch (IOException) { }
                    result.Status = LoadStatus.RecoveredFromBackup;
                    result.Inventory = fromBackup;
                    result.BackupDate = File.GetLastWriteTime(bak);
                    return result;
                }
            }
            result.Status = LoadStatus.UnreadableFresh;
            result.Inventory = new Inventory();
            return result;
        }

        /// <summary>Écrit la progression : progress.json.tmp, vérifié (relu et analysé), puis remplacement d'un coup. La version
        /// précédente valide devient progress.json.bak. Un progress.json illisible est mis de côté, pas écrasé.</summary>
        public static void Write(string dir, string json, DateTime now)
        {
            WriteAtomic(dir, json, now, keepPrevious: true);
        }

        static void WriteAtomic(string dir, string json, DateTime now, bool keepPrevious)
        {
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, FileName);
            string bak = Path.Combine(dir, BackupName);
            string tmp = Path.Combine(dir, TempName);
            if (!TryParse(json, out _)) throw new InvalidDataException("progression invalide : écriture refusée");

            if (File.Exists(path))
            {
                string current = null;
                try { current = File.ReadAllText(path); } catch (IOException) { }
                if (current != null && TryParse(current, out _))
                {
                    if (keepPrevious) File.Copy(path, bak, true);
                }
                else
                {
                    // Illisible au moment d'écrire : on le met de côté, on n'écrase rien.
                    File.Move(path, UniqueName(dir, "progress.corrompu-" + Stamp(now), ".json"));
                }
            }

            File.WriteAllText(tmp, json);
            string back;
            try { back = File.ReadAllText(tmp); }
            catch (IOException) { File.Delete(tmp); throw; }
            if (back != json || !TryParse(back, out _))
            {
                File.Delete(tmp);
                throw new IOException("écriture vérifiée en échec : progress.json inchangé");
            }
            ReplaceFile(tmp, path);   // remplacement d'un coup : jamais de fichier à moitié écrit
        }

        /// <summary>« Recommencer depuis le début » : déplace progress.json (et .bak) vers des fichiers d'archive, sans les
        /// supprimer. Renvoie le nom de l'archive principale (vide s'il n'y avait pas de progression).</summary>
        public static string Archive(string dir, DateTime now)
        {
            string path = Path.Combine(dir, FileName);
            string bak = Path.Combine(dir, BackupName);
            string stamp = Stamp(now);
            string archived = "";
            if (File.Exists(path))
            {
                string dest = UniqueName(dir, "progress.archive-" + stamp, ".json");
                File.Move(path, dest);
                archived = Path.GetFileName(dest);
            }
            if (File.Exists(bak))
            {
                File.Move(bak, UniqueName(dir, "progress.archive-" + stamp, ".bak.json"));
            }
            return archived;
        }

        /// <summary>Résumé d'un inventaire : pièces, articles achetés (hors matériel de départ), brevets.</summary>
        public static SaveSummary Summarize(Inventory inv)
        {
            var defaults = new HashSet<string>();
            foreach (var slot in ShopCatalog.WornSlots) defaults.Add(ShopCatalog.DefaultOf(slot));
            int articles = inv.Articles.Count(a => !defaults.Contains(a));
            return new SaveSummary
            {
                Coins = inv.Coins,
                Articles = articles,
                Licences = new MissionProgress(inv.Flags).LicenceCount,
                PilotName = inv.PilotName,
            };
        }

        /// <summary>Exporte la progression (JSON validé) dans `exportDir`, sous un nom daté. Renvoie le chemin complet.</summary>
        public static string Export(string json, string exportDir, DateTime now)
        {
            if (!TryParse(json, out _)) throw new InvalidDataException("progression invalide : export refusé");
            Directory.CreateDirectory(exportDir);
            string dest = UniqueName(exportDir, ExportPrefix + Stamp(now), ".json");
            string tmp = dest + ".tmp";
            File.WriteAllText(tmp, json);
            ReplaceFile(tmp, dest);
            return dest;
        }

        /// <summary>Copie d'export la plus récente du dossier (null s'il n'y en a aucune).</summary>
        public static string LatestExport(string exportDir)
        {
            if (!Directory.Exists(exportDir)) return null;
            string best = null;
            DateTime bestTime = DateTime.MinValue;
            foreach (var f in Directory.GetFiles(exportDir, ExportPrefix + "*.json"))
            {
                var t = File.GetLastWriteTime(f);
                if (best == null || t > bestTime) { best = f; bestTime = t; }
            }
            return best;
        }

        /// <summary>Importe une copie : validée d'abord (une copie invalide ne touche à rien) ; la progression actuelle devient
        /// progress.json.bak. Renvoie le résumé de la copie importée.</summary>
        public static SaveSummary Import(string sourcePath, string dir, DateTime now)
        {
            string json = File.ReadAllText(sourcePath);
            if (!TryParse(json, out var inv)) throw new InvalidDataException("copie invalide : importation refusée");
            WriteAtomic(dir, json, now, keepPrevious: true);
            return Summarize(inv);
        }

        /// <summary>Remplace `dest` par `tmp` d'un seul geste (File.Replace), ou déplace si `dest` n'existe pas. Compatible
        /// avec le profil .NET Standard 2.1 de Unity (pas de File.Move à trois arguments).</summary>
        static void ReplaceFile(string tmp, string dest)
        {
            if (File.Exists(dest)) File.Replace(tmp, dest, null);
            else File.Move(tmp, dest);
        }

        /// <summary>Nom de fichier libre dans `dir` : base + suffixe + extension, avec un numéro si le nom existe déjà.</summary>
        public static string UniqueName(string dir, string stem, string ext)
        {
            string candidate = Path.Combine(dir, stem + ext);
            for (int n = 2; File.Exists(candidate) || Directory.Exists(candidate); n++)
                candidate = Path.Combine(dir, stem + "-" + n + ext);
            return candidate;
        }
    }
}
