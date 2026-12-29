using UnityEngine;

// The real sky: the game has a sky picture (blue with clouds) that nothing
// drew; this hands it to the sky shader, which now draws it.
public static class SkyPicture
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GameObject go = new GameObject("Sky Picture");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Runner>();
    }

    private class Runner : MonoBehaviour
    {
        private float next;

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.3f;
            Texture sky = Shader.GetGlobalTexture("_Skybox");
            Shader.SetGlobalTexture("_VRSkyCube", sky);
            Shader.SetGlobalFloat("_VRSkyCubeOn", sky is Cubemap ? 1f : 0f);
        }
    }
}
