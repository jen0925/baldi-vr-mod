using UnityEngine;

// Dynamic depth of field (12-18, a tester: "more dynamic depth of field"),
// Mac only: whatever is in the middle of the screen is in focus, and the
// focus slides there smoothly when you look somewhere else (a real camera
// racking focus). Put on the school's camera; the characters are drawn by a
// camera after it, so they stay crisp.
public class DepthOfField : MonoBehaviour
{
    private static Material mat;
    private Camera cam;
    private float focus = 10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        // 12-18: turned off (a tester: "bad").
        if (true) return;
        GameObject go = new GameObject("Depth Of Field");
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
                if (c != null && c.name == "MainCamera" && c.targetTexture == null && c.GetComponent<DepthOfField>() == null)
                {
                    c.gameObject.AddComponent<DepthOfField>();
                    Debug.Log("[DoF] on " + c.name);
                }
        }
    }

    private void OnEnable()
    {
        cam = GetComponent<Camera>();
        cam.depthTextureMode |= DepthTextureMode.Depth;
    }

    private void Update()
    {
        // what's in the middle of the screen
        float want = 25f;
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (Physics.SphereCast(ray, 0.4f, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore)) want = Mathf.Max(hit.distance, 1.5f);
        // slide the focus there smoothly (quick, like a camera racking focus)
        focus = Mathf.Lerp(focus, want, 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));
    }

    private void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (Mathf.RoundToInt(Shader.GetGlobalFloat("_BaldiLightMode")) == 0 || Shader.GetGlobalFloat("_BaldiLite") > 0.5f) { Graphics.Blit(src, dst); return; }   // 12-19: Normal = plain old Baldi
        if (mat == null)
        {
            Shader s = Resources.Load<Shader>("VR/BaldiDoF");
            if (s == null || !s.isSupported) { Graphics.Blit(src, dst); return; }
            mat = new Material(s) { hideFlags = HideFlags.HideAndDontSave };
        }
        mat.SetFloat("_Focus", focus);
        mat.SetFloat("_Band", Mathf.Lerp(1.5f, 6f, Mathf.InverseLerp(3f, 40f, focus)));
        mat.SetFloat("_MaxBlur", Screen.height / 110f);
        mat.SetFloat("_Near", 1f);
        Graphics.Blit(src, dst, mat);
    }
}
