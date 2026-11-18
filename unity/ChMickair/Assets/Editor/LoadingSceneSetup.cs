using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ChMickair.Game.UI;

// Crée la scène « Chargement » (écran de chargement, v19) : une caméra noire sans étiquette MainCamera (la Vallée crée
// la sienne) et le composant LoadingScreen. Elle est la première scène du build (BuildMac) et charge « Vallee ».
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.LoadingSceneSetup.Create
// Ne touche pas à Vallee.unity.
namespace ChMickair.EditorTools
{
    public static class LoadingSceneSetup
    {
        public const string Path = "Assets/Scenes/Chargement.unity";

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
            new GameObject("Chargement").AddComponent<LoadingScreen>();
            EditorSceneManager.MarkSceneDirty(scene);
            bool ok = EditorSceneManager.SaveScene(scene, Path);
            Debug.Log("[Ch'Mickair] Scène de chargement : " + (ok ? "créée" : "ECHEC") + " → " + Path);
            if (!ok) EditorApplication.Exit(1);
        }
    }
}
