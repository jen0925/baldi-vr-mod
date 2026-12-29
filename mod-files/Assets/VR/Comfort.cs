using UnityEngine;

// Comfort settings (a tester), on their own page in the options (Comfort):
// comfort mode darkens the edges of the view while moving or turning, which
// helps with motion sickness; snap turning turns in 30-degree steps with the
// right stick instead of smoothly. Both off to begin with.
public static class Comfort
{
    private const string VignetteKey = "BaldiVR.ComfortMode", SnapKey = "BaldiVR.SnapTurn";

    public static bool Vignette
    {
        get => PlayerPrefs.GetInt(VignetteKey, 0) == 1;
        set { PlayerPrefs.SetInt(VignetteKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static bool SnapTurn
    {
        get => PlayerPrefs.GetInt(SnapKey, 0) == 1;
        set { PlayerPrefs.SetInt(SnapKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    // How much the player is moving or turning (0 still, 1 a lot), set each frame by PlayerMovement.
    public static float Moving;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GameObject runner = new GameObject("Comfort");
        Object.DontDestroyOnLoad(runner);
        runner.AddComponent<Runner>();
    }

    private class Runner : MonoBehaviour
    {
        private Renderer ring;
        private Material material;
        private float shown;

        private void LateUpdate()
        {
            Transform head = VRRig.Head;
            if (head == null) return;
            if (ring == null) Build(head);
            float want = Vignette && VRRig.InFullVR ? Mathf.Clamp01(Moving) : 0f;
            shown = Mathf.MoveTowards(shown, want, Time.unscaledDeltaTime * 3f);
            ring.enabled = shown > 0.01f;
            material.color = new Color(0f, 0f, 0f, shown * 0.92f);
            Moving = Mathf.MoveTowards(Moving, 0f, Time.unscaledDeltaTime * 4f);
        }

        // A black ring in front of the eyes: clear in the middle, dark at the edges.
        private void Build(Transform head)
        {
            const int size = 128;
            Texture2D picture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                    picture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.95f, d))));
                }
            picture.Apply();
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(quad.GetComponent<Collider>());
            quad.name = "Comfort Ring";
            quad.layer = VRRig.HudLayerIndex;
            quad.transform.SetParent(head, false);
            quad.transform.localPosition = new Vector3(0f, 0f, 0.12f);
            quad.transform.localScale = Vector3.one * 0.42f;
            material = new Material(Shader.Find("Sprites/Default")) { mainTexture = picture, renderQueue = 4000 };
            ring = quad.GetComponent<Renderer>();
            ring.sharedMaterial = material;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
