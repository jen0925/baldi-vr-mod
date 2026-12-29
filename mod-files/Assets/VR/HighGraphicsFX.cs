using UnityEngine;
using UnityEngine.SceneManagement;

// High Graphics (a tester, 11-24): the screen effects of "Baldi's Basics but
// With High Graphics Remastered" - chromatic aberration (its 0.5) and camera
// motion blur - only in the school and only while the High Graphics lighting
// (mode 19) is chosen. The game runs Unity's built-in pipeline, so this is a
// last full-view pass (Resources/VR/HighGfxFX). On the Mac and the flat screen
// a camera of its own draws it just after the school's cameras; in full VR it
// rides on the eyes, without the motion blur (blur that does not follow the
// head makes people sick).
public static class HighGraphicsFX
{
    private const int FxLayer = 30;           // "Map" is 30's name but nothing draws it in the school
    public static float Fringe = 0.09f;     // edge of view: under 1% of the view apart, soft like the mod
    public static float BlurAmount = 0.5f;   // the mod's motion blur intensity
    private const float MostBlur = 0.03f;     // of the view

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GameObject runner = new GameObject("VR High Graphics FX");
        Object.DontDestroyOnLoad(runner);
        runner.AddComponent<Runner>();
    }

    private class Runner : MonoBehaviour
    {
        private Material material;
        private Mesh quad;
        private Camera fxCamera;
        private GameObject flatQuad, eyeQuad;
        private Camera main;
        private float nextLook;
        private Quaternion lastTurn;
        private bool turnKnown;

        private void Start()
        {
            Shader shader = Resources.Load<Shader>("VR/HighGfxFX");
            if (shader == null) return;
            material = new Material(shader);
            material.SetFloat("_HGFringe", Fringe);
            quad = new Mesh();
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            quad.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        }

        private GameObject MakeQuad(string name, Transform parent, int layer)
        {
            GameObject made = new GameObject(name);
            made.transform.SetParent(parent, false);
            made.transform.localPosition = new Vector3(0f, 0f, 1f);
            made.layer = layer;
            made.AddComponent<MeshFilter>().sharedMesh = quad;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return made;
        }

        private void LateUpdate()
        {
            if (material == null) return;
            bool high = Mathf.RoundToInt(Shader.GetGlobalFloat("_BaldiLightMode")) == 19 && InSchool() && !(Shader.GetGlobalFloat("_BaldiLite") > 0.5f);   // 12-19: off in VR
            if (high && (main == null || !main.isActiveAndEnabled) && Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + 0.5f;
                main = null;
                foreach (Camera camera in Camera.allCameras) if (camera.name == "MainCamera") main = camera;
            }
            bool fullVR = VRRig.InFullVR && VRRig.Eyes != null;
            bool flat = high && !fullVR && main != null;
            bool eyes = high && fullVR;

            // Full VR: on the eyes, drawn after everything they see.
            if (eyes && eyeQuad == null) eyeQuad = MakeQuad("High Graphics FX (eyes)", VRRig.Eyes.transform, VRRig.HudLayerIndex);
            if (eyeQuad != null && eyeQuad.activeSelf != eyes) eyeQuad.SetActive(eyes);

            // Mac and flat screen: a camera of its own, just after the
            // school's cameras (and before the HUD canvases), into the same
            // picture.
            if (flat && fxCamera == null)
            {
                fxCamera = new GameObject("High Graphics FX Camera").AddComponent<Camera>();
                Object.DontDestroyOnLoad(fxCamera.gameObject);
                fxCamera.clearFlags = CameraClearFlags.Nothing;
                fxCamera.cullingMask = 1 << FxLayer;
                fxCamera.nearClipPlane = 0.1f;
                fxCamera.farClipPlane = 10f;
                fxCamera.stereoTargetEye = StereoTargetEyeMask.None;
                flatQuad = MakeQuad("High Graphics FX", fxCamera.transform, FxLayer);
            }
            if (fxCamera != null)
            {
                if (fxCamera.gameObject.activeSelf != flat) fxCamera.gameObject.SetActive(flat);
                if (flat)
                {
                    fxCamera.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
                    fxCamera.targetTexture = main.targetTexture;
                    fxCamera.rect = main.rect;
                    fxCamera.depth = main.depth + 0.0015f;   // after the billboards (+0.001), before the HUD camera (+0.002), like the mod where the HUD is clean
                }
            }

            // Motion blur: how far the view turned since last frame, on screen.
            Vector4 blur = Vector4.zero;
            Camera view = flat ? main : null;   // no motion blur in full VR (a tester asked to take it off, 11-28)
            if (view != null)
            {
                Quaternion turn = view.transform.rotation;
                if (turnKnown)
                {
                    Vector3 before = view.WorldToViewportPoint(view.transform.position + lastTurn * Vector3.forward);
                    Vector2 moved = new Vector2(before.x - 0.5f, before.y - 0.5f) * BlurAmount;
                    if (before.z > 0f) blur = Vector2.ClampMagnitude(moved, MostBlur);
                }
                lastTurn = turn;
                turnKnown = true;
            }
            else turnKnown = false;
            material.SetVector("_HGBlur", blur);
            material.SetFloat("_HGFringe", Fringe);   // the Lighting Tuner can change it
        }

        private static bool InSchool()
        {
            string scene = SceneManager.GetActiveScene().name;
            return scene != "MainMenu" && scene != "Warning" && scene != "ClassicLauncher" && scene != "Logo" && !scene.StartsWith("Camp");
        }
    }
}
