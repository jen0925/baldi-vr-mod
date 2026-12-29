using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// High Graphics colour bounce (a tester, 11-24): light picks up the colour of
// what it hits, so the red lockers throw a soft red glow on the floor in front
// of them. When a school has loaded, every coloured thing in it (lockers,
// doors, machines, posters - not the rooms' own walls, floors and ceilings) is
// painted by its average colour into a small map over the school, four
// squares to a tile, then blurred so the glow spreads softly. The school's
// shaders read it in the High Graphics lighting only (_BaldiBounce).
public static class BounceMap
{
    private const int PerTile = 4;          // map squares per 10-unit tile
    private const int BlurPasses = 2;
    private const float Strength = 1.6f;
    private static readonly Color LockerRed = new Color(0.7f, 0.04f, 0.03f);   // soft red, before Strength (0.4 barely showed)
    private const float LockerWeight = 4f;   // wins over other things in the same square

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        Shader.SetGlobalTexture("_BaldiBounce", Texture2D.blackTexture);
        Shader.SetGlobalVector("_BaldiBounceST", Vector4.zero);
        GameObject runner = new GameObject("VR Bounce Map");
        Object.DontDestroyOnLoad(runner);
        runner.AddComponent<Runner>();
        SceneManager.sceneLoaded += (scene, mode) => Runner.Dirty = true;
    }

    private class Runner : MonoBehaviour
    {
        public static bool Dirty = true;
        private float due = -1f;
        private Texture builtFor;
        private Texture2D map;
        private Coroutine building;

        // 12-26 (a tester: "it's really laggy"): the map was made all at once,
        // over a million squares, and the game stood still for it 3 seconds into
        // every school. Now it is a little each frame, and only as big as the
        // school (past its edge there is nothing in it).
        private const double Budget = 1.5;      // milliseconds a frame
        private const int Margin = 8;           // squares past the edge (the blur reaches 4)
        private readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        private bool Enough => clock.Elapsed.TotalMilliseconds > Budget;

        private struct Patch { public int x0, x1, z0, z1; public Color chroma; public float count; }
        private readonly Dictionary<Texture, Color> average = new Dictionary<Texture, Color>();

        private void Update()
        {
            // Every lighting but "Normal (off)" now (11-29: the red glow under
            // the lockers shows in all of them).
            // (12-18: on in Normal too)
            if (Dirty)
            {
                Dirty = false; due = Time.unscaledTime + 3f; builtFor = null;
                if (building != null) { StopCoroutine(building); building = null; }
            }
            if (due < 0f || Time.unscaledTime < due) return;
            Texture2D light = FindLightMap();
            if (light == null) { due = Time.unscaledTime + 1f; return; }
            if (light == builtFor) { due = -1f; return; }
            building = StartCoroutine(Build(light));
            builtFor = light;
            due = -1f;
        }

        private static Texture2D FindLightMap()
        {
            foreach (Renderer r in Object.FindObjectsOfType<Renderer>())
            {
                Material m = r.sharedMaterial;
                if (m != null && m.HasProperty("_LightMap") && m.GetTexture("_LightMap") is Texture2D t && t.width > 1) return t;
            }
            return null;
        }

        private IEnumerator Build(Texture2D light)
        {
            int w = light.width * PerTile, h = light.height * PerTile;
            float square = 10f / PerTile;
            int lockers = 0, right = 0, top = 0;
            List<Patch> patches = new List<Patch>();
            Renderer[] renderers = Object.FindObjectsOfType<Renderer>();
            yield return null;
            clock.Restart();
            foreach (Renderer r in renderers)
            {
                if (Enough) { yield return null; clock.Restart(); }
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue;
                Material m = r.sharedMaterial;
                // Red lockers (a tester, 11-29): a soft red light on the floor
                // under and in front of them. Checked first, by name (blue ones
                // left out): their texture and shader made the colour test
                // below skip them (0 found on the first try).
                bool redLocker = m != null && IsLocker(r.transform) && !NameHas(r.transform, "blue");
                Color chroma;
                Bounds b = r.bounds;
                float count = 1f;
                if (redLocker)
                {
                    if (lockers == 0) Debug.Log($"[Bounce] first locker: {r.name} shader {(m.shader != null ? m.shader.name : "-")} size {b.size}");
                    lockers++;
                    chroma = LockerRed;
                    count = LockerWeight;
                    b.Expand(new Vector3(square * 0.5f, 0f, square * 0.5f));   // just in front (11-29: 2 squares spread too far)
                }
                else
                {
                    if (m == null || !m.HasProperty("_MainTex")) continue;
                    string shader = m.shader != null ? m.shader.name : "";
                    if (shader.Contains("Tile") || shader.Contains("Sprite") || shader.Contains("Billboard")) continue;
                    Texture tex = m.GetTexture("_MainTex");
                    if (tex == null) continue;
                    Color c = Average(tex);
                    // Colourful things bounce; white, grey and black ones barely.
                    float grey = c.grayscale;
                    float vivid = Mathf.Clamp01((Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b))) * 1.5f);
                    if (vivid < 0.05f) continue;
                    chroma = new Color(c.r - grey, c.g - grey, c.b - grey) * vivid;
                }
                if (b.size.y > 30f || b.size.x > 60f || b.size.z > 60f) continue;
                Patch patch = new Patch
                {
                    x0 = Mathf.Clamp(Mathf.FloorToInt(b.min.x / square), 0, w - 1), x1 = Mathf.Clamp(Mathf.FloorToInt(b.max.x / square), 0, w - 1),
                    z0 = Mathf.Clamp(Mathf.FloorToInt(b.min.z / square), 0, h - 1), z1 = Mathf.Clamp(Mathf.FloorToInt(b.max.z / square), 0, h - 1),
                    chroma = chroma, count = count
                };
                right = Mathf.Max(right, patch.x1);
                top = Mathf.Max(top, patch.z1);
                patches.Add(patch);
            }
            // The school's far edges: the last thing in it that is solid.
            foreach (Collider solid in Object.FindObjectsOfType<Collider>())
            {
                if (solid.isTrigger || solid.attachedRigidbody != null) continue;
                Bounds b = solid.bounds;
                right = Mathf.Max(right, Mathf.CeilToInt(Mathf.Min(b.max.x / square, w)));
                top = Mathf.Max(top, Mathf.CeilToInt(Mathf.Min(b.max.z / square, h)));
            }
            w = Mathf.Min(w, right + 1 + Margin);
            h = Mathf.Min(h, top + 1 + Margin);
            yield return null;
            clock.Restart();

            Color[] sum = new Color[w * h];
            float[] weight = new float[w * h];
            foreach (Patch patch in patches)
            {
                for (int z = patch.z0; z <= patch.z1; z++)
                    for (int x = patch.x0; x <= patch.x1; x++)
                    {
                        sum[z * w + x] += patch.chroma * patch.count;
                        weight[z * w + x] += patch.count;
                    }
                if (Enough) { yield return null; clock.Restart(); }
            }
            for (int z = 0; z < h; z++)
            {
                for (int i = z * w; i < (z + 1) * w; i++) if (weight[i] > 0f) sum[i] /= weight[i];
                if (Enough) { yield return null; clock.Restart(); }
            }
            Color[] spare = new Color[w * h];
            for (int pass = 0; pass < BlurPasses; pass++)
            {
                IEnumerator blur = Blur(sum, spare, w, h);
                while (blur.MoveNext()) yield return null;
            }
            // Ambient occlusion (12-18, a tester "add ambient occlusion"):
            // how much of each square is solid (walls, lockers, desks - not
            // people), blurred, kept in the map's alpha. Floors darken softly
            // along walls, corners most; the shader reads it (BaldiOcclusion).
            Color[] occ = new Color[w * h];
            Collider[] hits = new Collider[8];
            Vector3 half = new Vector3(square * 0.5f, 2.5f, square * 0.5f);
            int solidCount = 0;
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    if ((x & 15) == 0 && Enough) { yield return null; clock.Restart(); }
                    Vector3 at = new Vector3((x + 0.5f) * square, 3f, (z + 0.5f) * square);
                    int n = Physics.OverlapBoxNonAlloc(at, half, hits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n; k++)
                        if (hits[k] != null && hits[k].attachedRigidbody == null) { occ[z * w + x].r = 1f; solidCount++; break; }
                }
            IEnumerator soften = Blur(occ, spare, w, h);
            while (soften.MoveNext()) yield return null;
            // 12-18 (a tester: the painted-on red light under lockers and
            // desks - "get rid of it"): no colour glow, only the shadows.
            // 12-19 (a tester picked "light bouncing color"): back, but faint
            const float faint = Strength * 0.35f;
            for (int z = 0; z < h; z++)
            {
                for (int i = z * w; i < (z + 1) * w; i++) sum[i] = new Color(sum[i].r * faint, sum[i].g * faint, sum[i].b * faint, occ[i].r);
                if (Enough) { yield return null; clock.Restart(); }
            }
            Debug.Log($"[AO] {solidCount} of {occ.Length} squares solid");
            if (map == null || map.width != w || map.height != h)
            {
                if (map != null) Object.Destroy(map);
                map = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true);
                map.filterMode = FilterMode.Bilinear;
                map.wrapMode = TextureWrapMode.Clamp;
            }
            yield return null;
            map.SetPixels(sum);
            map.Apply();
            Shader.SetGlobalTexture("_BaldiBounce", map);
            Shader.SetGlobalVector("_BaldiBounceST", new Vector4(1f / (w * square), 1f / (h * square), 0f, 0f));
            Debug.Log($"[Bounce] map {w}x{h} built, {lockers} red locker parts glowing");
            building = null;
        }

        private static bool NameHas(Transform t, string word)
        {
            for (int up = 0; t != null && up < 4; up++, t = t.parent)
            {
                if (t.name.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        // The locker's picture is on a child ("GameObject"), so its parents count too.
        private static bool IsLocker(Transform t)
        {
            for (int up = 0; t != null && up < 4; up++, t = t.parent)
            {
                if (t.name.IndexOf("locker", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        // Softened in place, a few rows at a time.
        private IEnumerator Blur(Color[] src, Color[] spare, int w, int h)
        {
            for (int z = 0; z < h; z++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color s = Color.clear;
                    for (int k = -2; k <= 2; k++) s += src[z * w + Mathf.Clamp(x + k, 0, w - 1)];
                    spare[z * w + x] = s / 5f;
                }
                if (Enough) { yield return null; clock.Restart(); }
            }
            for (int z = 0; z < h; z++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color s = Color.clear;
                    for (int k = -2; k <= 2; k++) s += spare[Mathf.Clamp(z + k, 0, h - 1) * w + x];
                    src[z * w + x] = s / 5f;
                }
                if (Enough) { yield return null; clock.Restart(); }
            }
        }

        // A texture's average colour, read on the graphics card (works for
        // textures that can't be read directly too).
        private Color Average(Texture tex)
        {
            if (average.TryGetValue(tex, out Color known)) return known;
            RenderTexture small = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(tex, small);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = small;
            Texture2D read = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, 8, 8), 0, 0);
            read.Apply();
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(small);
            Color total = Color.clear;
            float seen = 0f;
            foreach (Color c in read.GetPixels())
            {
                if (c.a < 0.5f) continue;
                total += c;
                seen += 1f;
            }
            Object.Destroy(read);
            Color result = seen > 0f ? total / seen : Color.clear;
            average[tex] = result;
            return result;
        }
    }
}
