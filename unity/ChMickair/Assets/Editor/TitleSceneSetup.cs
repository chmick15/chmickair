using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ChMickair.Game.UI;

// Crée la scène « Titre » (écran titre, v20) : une caméra noire et le composant TitleScreen, qui construit toute son
// interface au réveil (fond de la vallée, boutons, dialogues). Première scène du build (BuildMac).
//   tools/unity_batch.sh --nographics -executeMethod ChMickair.EditorTools.TitleSceneSetup.Create
// Ne touche pas aux autres scènes.
namespace ChMickair.EditorTools
{
    public static class TitleSceneSetup
    {
        public const string Path = "Assets/Scenes/Titre.unity";

        public static void Create()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects())
                if (go.GetComponent<Camera>() != null) Object.DestroyImmediate(go);
            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            camGo.tag = "Untagged";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            new GameObject("Titre").AddComponent<TitleScreen>();
            EditorSceneManager.MarkSceneDirty(scene);
            bool ok = EditorSceneManager.SaveScene(scene, Path);
            Debug.Log("[Ch'Mickair] Scène titre : " + (ok ? "créée" : "ECHEC") + " → " + Path);
            if (!ok) EditorApplication.Exit(1);
        }
    }
}
