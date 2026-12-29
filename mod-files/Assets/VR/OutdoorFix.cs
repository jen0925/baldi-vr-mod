using System.Collections.Generic;
using UnityEngine;

// "Fix the fence" (12-19, a tester: the fence clips through the window,
// multiple fences everywhere outside). Each outdoor area has the real fence
// (its tile walls) AND a big flat picture of a fence and sky (the game's
// far background, PlaygroundRoomFunction/Skybox/Quad 5-8) at exactly the
// same edges, so the picture poked through the real fence. The pictures are
// moved out behind the fence: grown and pushed away from the middle of the
// area by the same amount, so from inside they look exactly the same size,
// just far away, and never touch the real fence.
public static class OutdoorFix
{
    private const float Push = 3f;     // pictures this many times further out (and bigger)
    private const float EyeHeight = 5f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GameObject go = new GameObject("Outdoor Fence Fix");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Runner>();
    }

    private class Runner : MonoBehaviour
    {
        private static readonly System.Type Playground = System.Type.GetType("PlaygroundRoomFunction, Assembly-CSharp");
        private readonly HashSet<int> done = new HashSet<int>();
        private float next;

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            // 12-26 (lag): only the outdoor areas themselves are looked for. It
            // read the name of every object in the school once a second.
            if (Playground == null) return;
            foreach (Object area in Object.FindObjectsOfType(Playground))
            {
                Transform t = ((Component)area).transform.Find("Skybox");
                if (t == null || !done.Add(t.GetInstanceID())) continue;
                List<Renderer> quads = new List<Renderer>();
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) quads.Add(r);
                if (quads.Count == 0) continue;
                // 12-19 later ("just delete them"): the fence pictures are removed.
                foreach (Renderer r in quads) r.gameObject.SetActive(false);
                Debug.Log($"[Outdoor] deleted {quads.Count} fence pictures round {t.parent.parent?.name}");
            }
        }
    }
}
