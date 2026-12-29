using UnityEngine;

// Lamp glow (12-19, a tester picked it from the "more realistic" list), Mac
// only: the brightest parts of the picture - lamps, sunny windows, shine -
// glow softly round their edges, like bright light does in real eyes.
public class LampGlow : MonoBehaviour
{
    private static Material mat;
    private const int Levels = 5;
    private readonly RenderTexture[] chain = new RenderTexture[Levels];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (!Smooth.On) return;
        GameObject go = new GameObject("Lamp Glow");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Finder>();
    }

    private class Finder : MonoBehaviour
    {
        private float next;
        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            foreach (Camera c in Camera.allCameras)
                if (c != null && c.name == "MainCamera" && c.targetTexture == null && c.GetComponent<LampGlow>() == null)
                {
                    c.gameObject.AddComponent<LampGlow>();
                    Debug.Log("[Glow] on " + c.name);
                }
        }
    }

    private void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (Mathf.RoundToInt(Shader.GetGlobalFloat("_BaldiLightMode")) == 0 || Shader.GetGlobalFloat("_BaldiLite") > 0.5f) { Graphics.Blit(src, dst); return; }   // 12-19: Normal = plain old Baldi
        Camera me = GetComponent<Camera>(); if (me != null) me.depthTextureMode |= DepthTextureMode.Depth;   // so the sky can be left out of the glow
        if (mat == null)
        {
            Shader s = Resources.Load<Shader>("VR/BaldiGlow");
            if (s == null || !s.isSupported) { Graphics.Blit(src, dst); return; }
            mat = new Material(s) { hideFlags = HideFlags.HideAndDontSave };
        }
        mat.SetFloat("_Threshold", 0.78f);
        mat.SetFloat("_Amount", 0.9f);
        int w = src.width / 2, h = src.height / 2;
        int n = 0;
        for (; n < Levels && w >= 8 && h >= 8; n++, w /= 2, h /= 2)
            chain[n] = RenderTexture.GetTemporary(w, h, 0, src.format);
        Graphics.Blit(src, chain[0], mat, 0);
        for (int i = 1; i < n; i++) Graphics.Blit(chain[i - 1], chain[i], mat, 1);
        for (int i = n - 1; i > 0; i--) Graphics.Blit(chain[i], chain[i - 1], mat, 2);
        mat.SetTexture("_Glow", chain[0]);
        Graphics.Blit(src, dst, mat, 3);
        for (int i = 0; i < n; i++) { RenderTexture.ReleaseTemporary(chain[i]); chain[i] = null; }
    }
}
