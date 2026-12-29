using UnityEditor;
using UnityEngine;

// Baldi > Lighting Tuner (a tester, 11-26): opens the lighting sliders.
public static class LightingTunerMenu
{
    private const string Path = "Assets/Resources/VR/LightingTune.asset";

    [MenuItem("Baldi/Lighting Tuner")]
    public static void Open()
    {
        LightingTune tune = AssetDatabase.LoadAssetAtPath<LightingTune>(Path);
        if (tune == null)
        {
            tune = ScriptableObject.CreateInstance<LightingTune>();
            AssetDatabase.CreateAsset(tune, Path);
            AssetDatabase.SaveAssets();
        }
        Selection.activeObject = tune;
        EditorGUIUtility.PingObject(tune);
        EditorApplication.ExecuteMenuItem("Window/General/Inspector");
    }

    // Batch mode: make the file without opening anything.
    public static void Make()
    {
        if (AssetDatabase.LoadAssetAtPath<LightingTune>(Path) == null)
        {
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<LightingTune>(), Path);
            AssetDatabase.SaveAssets();
        }
        Debug.Log("[Tuner] LightingTune ready");
    }
}
