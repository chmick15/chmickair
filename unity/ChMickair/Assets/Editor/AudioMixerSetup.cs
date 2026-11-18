using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

// Crée le mixeur de sons du jeu : Assets/Resources/Audio/ChMickairMixer.mixer, groupes
// Vario, Ambiance, Effets, Interface (enfants de Master), volumes exposés au script :
// VolVario, VolAmbiance, VolEffets, VolInterface (en dB). Refait le fichier s'il existe.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.AudioMixerSetup.Create
// Unity n'offre pas d'API publique pour créer un mixeur : on appelle les méthodes de l'éditeur
// (UnityEditor.Audio.AudioMixerController) par réflexion ; les résultats sont vérifiés par le test
// AudioTests (groupes trouvés, paramètres exposés modifiables).
namespace ChMickair.EditorTools
{
    public static class AudioMixerSetup
    {
        const string ResourcesDir = "Assets/Resources";
        const string Dir = "Assets/Resources/Audio";
        const string Path = "Assets/Resources/Audio/ChMickairMixer.mixer";
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        static readonly (string group, string param)[] Groups =
        {
            ("Vario", "VolVario"),
            ("Ambiance", "VolAmbiance"),
            ("Effets", "VolEffets"),
            ("Interface", "VolInterface"),
        };

        public static void Create()
        {
            if (!AssetDatabase.IsValidFolder(ResourcesDir)) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder(ResourcesDir, "Audio");
            if (AssetDatabase.LoadAssetAtPath<AudioMixer>(Path) != null) AssetDatabase.DeleteAsset(Path);

            var ctrlType = typeof(Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerController");
            if (ctrlType == null) throw new Exception("UnityEditor.Audio.AudioMixerController introuvable");

            var create = ctrlType.GetMethod("CreateMixerControllerAtPath", Any);
            object ctrl = create.Invoke(null, new object[] { Path });
            object master = Get(ctrl, "masterGroup");
            var exposed = new System.Collections.Generic.List<(string name, object guid)>();
            if (master == null) throw new Exception("masterGroup absent");

            foreach (var (group, param) in Groups)
            {
                object child = Invoke(ctrl, "CreateNewGroup", group, false);
                Invoke(ctrl, "AddChildToParent", child, master);
                object guid = Invoke(child, "GetGUIDForVolume");
                exposed.Add((param, guid));
            }

            // Paramètres exposés : un tableau ExposedAudioParameter { guid, name } (champs publics).
            var pType = ctrlType.Assembly.GetType("UnityEditor.Audio.ExposedAudioParameter");
            var arr = Array.CreateInstance(pType, exposed.Count);
            for (int i = 0; i < exposed.Count; i++)
            {
                object p = Activator.CreateInstance(pType);
                pType.GetField("guid", Any).SetValue(p, exposed[i].guid);
                pType.GetField("name", Any).SetValue(p, exposed[i].name);
                arr.SetValue(p, i);
            }
            ctrlType.GetProperty("exposedParameters", Any).SetValue(ctrl, arr);

            // Valeur de départ (0 dB) de chaque volume dans l'instantané de départ : sans elle, SetFloat échoue.
            object snapshot = Get(ctrl, "startSnapshot");
            foreach (var e in exposed) Invoke(snapshot, "SetValue", e.guid, 0f);

            EditorUtility.SetDirty((UnityEngine.Object)ctrl);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            var check = AssetDatabase.LoadAssetAtPath<AudioMixer>(Path);
            if (check == null)
            {
                Debug.LogError("[Ch'Mickair] Mixeur non créé.");
                EditorApplication.Exit(1);
                return;
            }
            string found = string.Join(", ", Groups.Select(g => g.group + (check.FindMatchingGroups(g.group).Length > 0 ? " ok" : " MANQUANT")));
            Debug.Log("[Ch'Mickair] Mixeur créé : " + Path + " (" + found + ")");
        }

        static object Get(object target, string prop) =>
            target.GetType().GetProperty(prop, Any).GetValue(target);


        static object Invoke(object target, string name, params object[] args)
        {
            var m = target.GetType().GetMethods(Any).First(x => x.Name == name && x.GetParameters().Length == args.Length);
            return m.Invoke(target, args);
        }
    }
}
