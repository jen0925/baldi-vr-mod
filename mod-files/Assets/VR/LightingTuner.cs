using UnityEngine;

// Lighting Tuner (a tester, 11-26): sends the sliders in
// Resources/VR/LightingTune to the school's shaders every frame, so dragging
// one while playing changes the High Graphics lighting at once. In a build
// the numbers are just the saved ones.
public static class LightingTuner
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        LightingTune tune = Resources.Load<LightingTune>("VR/LightingTune");
        if (tune == null) return;   // no file: the shaders keep their old numbers
        GameObject runner = new GameObject("VR Lighting Tuner");
        Object.DontDestroyOnLoad(runner);
        runner.AddComponent<Runner>().tune = tune;
    }

    private class Runner : MonoBehaviour
    {
        public LightingTune tune;

        private void Update()
        {
            if (tune == null) return;
#if UNITY_EDITOR
            if (tune.forceHighGraphics) Shader.SetGlobalFloat("_BaldiLightMode", 19f);
#endif
            Shader.SetGlobalVector("_BaldiTuneA", new Vector4(tune.brightness, tune.darkRoomLight, tune.cornerShadows, tune.lampPools));
            Shader.SetGlobalVector("_BaldiTuneB", new Vector4(tune.floorShine, tune.floorSheen, tune.wallGloss, tune.shineSharpness));
            Shader.SetGlobalVector("_BaldiTuneC", new Vector4(tune.colourGlow, tune.smoothness, tune.roomLight, 0f));
            Shader.SetGlobalColor("_BaldiTint", tune.lightColour);
            Shader.SetGlobalFloat("_BaldiTuneOn", 1f);
            // Baldi's width from the Lighting Tuner (12-15). In Unity the
            // slider wins every frame; in a build it is the starting width.
#if UNITY_EDITOR
            // (Baldi's thickness is not set here.)
#endif
            Shader.SetGlobalFloat("_BaldiMetal", tune.metal);   // the metal look (12-18)
            HighGraphicsFX.Fringe = tune.rainbowEdges;
            HighGraphicsFX.BlurAmount = tune.motionBlur;
        }
    }
}
