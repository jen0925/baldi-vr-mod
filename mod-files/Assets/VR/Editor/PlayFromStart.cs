using UnityEditor;
using UnityEditor.SceneManagement;

// Pressing Play in Unity always starts the real game from its first scene
// (the launcher), whatever scene is open in the editor - an empty "Untitled"
// scene played nothing (a tester, 12-17).
[InitializeOnLoad]
public static class PlayFromStart
{
    static PlayFromStart()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorBuildSettings.scenes.Length == 0) return;
            SceneAsset first = AssetDatabase.LoadAssetAtPath<SceneAsset>(EditorBuildSettings.scenes[0].path);
            if (first != null) EditorSceneManager.playModeStartScene = first;
        };
    }
}
