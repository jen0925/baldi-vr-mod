using UnityEngine;

// In VR the fancy graphics are turned off, because they were too slow:
// _BaldiLite = 1 means no floor reflections, shine, smoothing, light beams,
// lamp glow or blur. The lighting colors stay.
public class VRLite : MonoBehaviour
{
    public static bool On { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GameObject go = new GameObject("VR Lite");
        DontDestroyOnLoad(go);
        go.AddComponent<VRLite>();
    }

    private void Update()
    {
        bool on = VRRig.InVR;
        if (on != On || Time.frameCount % 120 == 0)
        {
            if (on != On) Debug.Log("[VRLite] " + (on ? "on" : "off"));
            On = on;
            Shader.SetGlobalFloat("_BaldiLite", on ? 1f : 0f);
        }
    }
}
