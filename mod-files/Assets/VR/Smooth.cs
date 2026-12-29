using UnityEngine;

// 12-18 (a tester): "smooth everything out". On the Mac only (the Quest
// can't afford it): 8x anti-aliasing, sharp pictures at a slant
// (anisotropic; blurring the pictures was "so blurry", taken out), for smooth edges, and the floor
// reflection drawn at twice the size (FloorReflection reads Mac).
public static class Smooth
{
    public static bool On => Application.platform != RuntimePlatform.Android;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (!On) return;
        GameObject go = new GameObject("Smooth Everything");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Runner>();
    }

    private class Runner : MonoBehaviour
    {
        private void Update()
        {
            QualitySettings.antiAliasing = 8;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
        }
    }
}
