using System.Collections.Generic;
using UnityEngine;

// In VR every character, item and object standing in the school gets a sharp,
// hard-edged shadow on the floor, which follows it as it moves. A character or
// item casts its own shape (Baldi's shadow is Baldi, the scissors' shadow is
// scissors), laid on the floor and stretched away from the light; solid things
// like desks cover their footprint, and the player has a round one. New ones
// (characters spawning, items dropped) are picked up every couple of seconds;
// shadows are hidden outside VR, so the flat game stays as made.
public static class Shadows
{
    private const float Size = 0.75f;   // of the sprite's width
    private const float Lift = 0.03f;   // above the floor, in game units
    private const float SchoolFloor = 0f; // the school's floor, when nothing below is solid
    // Which way shapes' shadows fall along the floor, and how long they are
    // for their height: a light high up and off to one side.
    private static readonly Vector3 Away = new Vector3(0.6f, 0f, 0.8f);  // straight under a lamp
    private const float Tile = 10f;            // the school's tiles; a ceiling light over each
    private const float CeilingHeight = 10f;
    private const float MinLength = 0.35f;     // of the thing's height
    private const float MaxLength = 1.3f;
    private static MeshRenderer handShadow;
    private static MeshRenderer padShadow;

    private class Cast
    {
        public Renderer source;
        public Transform shadow;
        public float floor;
        public bool shaped;            // casts its own picture's shape
        public MeshRenderer drawn;
        public Sprite sprite;          // the picture last given to the shadow
        public bool placed;
        public Vector3 lastCentre;     // where the thing was when last placed
    }

    private static readonly List<Cast> casts = new List<Cast>();

    // Every cutout, for its thickness (see Thickness).
    private static readonly List<Renderer> cutouts = new List<Renderer>();
    // Lockers, made shiny (12-18, a tester: just the lockers and the floors).
    private static readonly List<Renderer> shiny = new List<Renderer>();
    private static MaterialPropertyBlock shineBlock;
    private const float ThinThickness = 0.35f;
    private const float PeopleThickness = 0.2f;
    private static MaterialPropertyBlock block;
    private static readonly HashSet<Renderer> known = new HashSet<Renderer>();
    private static Material material;
    private static Material shapeMaterial;
    private static Mesh quad;
    private static GameObject root;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GameObject runner = new GameObject("VR Shadows");
        Object.DontDestroyOnLoad(runner);
        runner.AddComponent<Runner>();
    }

    private class Runner : MonoBehaviour
    {
        private float next;

        private void LateUpdate()
        {
            bool on = VRRig.InVR && !(Mathf.RoundToInt(Shader.GetGlobalFloat("_BaldiLightMode")) == 0);   // 12-19: not in Normal (plain old Baldi)
            if (root != null && root.activeSelf != on) root.SetActive(on);
            LoadPerSprite();
            LoadTurn();
            if (TurnChanged) { TurnChanged = false; SaveTurn(); }
            Turn();
            if (ThickChanged) { ThickChanged = false; Thicknesses(); SaveThickness(); }
            if (SpriteChanged) { SpriteChanged = false; SavePerSprite(); }
            if (!on)
            {
                // Off VR (the Mac) there are no shadows, but characters are as
                // wide as in VR (12-18).
                if (Time.unscaledTime >= next) { next = Time.unscaledTime + 4f; Find(); Thicknesses(); }
                return;
            }
            if (Time.unscaledTime >= next)
            {
                // Looking through the whole level is slow, so not too often.
                // (soon after a level starts, then only now and then)
                next = Time.unscaledTime + (Time.timeSinceLevelLoad < 6f ? 2f : 8f);
                Find();
                Thicknesses();
                SaveThickness();
            }
            Follow();
        }
    }

    private static void Find()
    {
        if (material == null)
        {
            Shader shader = Resources.Load<Shader>("VR/HardShadow");
            if (shader == null) return;
            material = new Material(shader);
            Shader shapes = Resources.Load<Shader>("VR/SpriteShadow");
            shapeMaterial = shapes != null ? new Material(shapes) : material;
            GameObject maker = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad = maker.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(maker);
            root = new GameObject("VR Shadow Set");
            Object.DontDestroyOnLoad(root);
        }
        known.RemoveWhere(renderer => renderer == null);   // here, not every frame (12-26, lag)
        foreach (Renderer renderer in Object.FindObjectsOfType<Renderer>())
        {
            if (known.Contains(renderer)) continue;
            Material shared = renderer.sharedMaterial;
            if (shared == null || shared.shader == null) continue;
            string shader = shared.shader.name;
            bool cutout = shader.Contains("SpriteStandard");
            known.Add(renderer);
            if (cutout) cutouts.Add(renderer);
            Bounds bounds = renderer.bounds;
            // Cutouts, and solid objects standing on the floor (desks, tables,
            // machines): not the school's walls, floors and ceilings, not flat
            // things on walls, nothing huge.
            bool standing = shader.Contains("Shader Graphs/Standard") && renderer is MeshRenderer
                && bounds.size.y < 14f && bounds.min.y < 6f && bounds.min.y > -1f
                && Mathf.Min(bounds.size.x, bounds.size.z) > 0.8f && Mathf.Max(bounds.size.x, bounds.size.z) < 25f;
            if (!cutout && !standing) continue;
            // Lockers, and other solid things standing against a wall, need no
            // shadow (theirs only ended up hidden inside them).
            if (IsLocker(renderer.transform)) { shiny.Add(renderer); continue; }   // lockers: shiny (12-18), no shadow
            if (standing && AgainstWall(renderer, bounds)) continue;
            float floor = Physics.Raycast(bounds.center, Vector3.down, out RaycastHit hit, bounds.extents.y + 6f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : SchoolFloor;
            if (bounds.min.y - floor > 8f) continue;
            GameObject shadow = new GameObject("Shadow", typeof(MeshFilter), typeof(MeshRenderer));
            shadow.transform.SetParent(root.transform, false);
            shadow.GetComponent<MeshFilter>().sharedMesh = quad;
            MeshRenderer drawn = shadow.GetComponent<MeshRenderer>();
            bool shaped = cutout && shapeMaterial != material;
            drawn.sharedMaterial = shaped ? shapeMaterial : material;
            drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            shadow.layer = 0;
            casts.Add(new Cast { source = renderer, shadow = shadow.transform, floor = floor, shaped = shaped, drawn = drawn });
        }
    }

    private static readonly Dictionary<Transform, Vector3> baseScale = new Dictionary<Transform, Vector3>();

    // 12-18 (a tester): how characters turn to face you, and how
    // fast. They turn in steps of TurnStep degrees, at most one step
    // every TurnWait seconds, each step taking TurnSnap seconds (0 = a jump).
    public static float TurnStep = 20f, TurnWait = 0f, TurnSnap = 0f;
    public static bool TurnOn = true, TurnChanged;
    private static bool turnLoaded;
    private class TurnState { public float face, from, to, start, next; public bool set; }
    private static readonly System.Collections.Generic.Dictionary<Renderer, TurnState> turning = new System.Collections.Generic.Dictionary<Renderer, TurnState>();
    private static readonly System.Collections.Generic.List<Renderer> characters = new System.Collections.Generic.List<Renderer>();
    private static MaterialPropertyBlock turnBlock;

    [RuntimeInitializeOnLoadMethod]
    private static void WatchQuit() { Application.quitting += () => Debug.Log("[Quit] game quitting at " + Time.realtimeSinceStartup); }

    public static string TurnText() => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2},{3}", TurnStep, TurnWait, TurnSnap, TurnOn ? 1 : 0);

    private static void LoadTurn()   // main thread only (PlayerPrefs)
    {
        if (turnLoaded) return;
        turnLoaded = true;
        TurnStep = PlayerPrefs.GetFloat("VRTurnStep", 20f);
        TurnWait = PlayerPrefs.GetFloat("VRTurnWait", 0f);
        TurnSnap = PlayerPrefs.GetFloat("VRTurnSnap", 0f);
        TurnOn = PlayerPrefs.GetInt("VRTurnOn", 1) == 1;
    }

    private static void SaveTurn()
    {
        PlayerPrefs.SetFloat("VRTurnStep", TurnStep);
        PlayerPrefs.SetFloat("VRTurnWait", TurnWait);
        PlayerPrefs.SetFloat("VRTurnSnap", TurnSnap);
        PlayerPrefs.SetInt("VRTurnOn", TurnOn ? 1 : 0);
        PlayerPrefs.Save();
    }

    // Every frame: each character turns toward you in choppy steps.
    private static void Turn()
    {
        if (characters.Count == 0) return;
        Vector3 eye;
        if (VRRig.EyePosition.HasValue) eye = VRRig.EyePosition.Value;
        else if (Camera.main != null) eye = Camera.main.transform.position;
        else return;
        if (turnBlock == null) turnBlock = new MaterialPropertyBlock();
        float now = Time.time;
        for (int i = characters.Count - 1; i >= 0; i--)
        {
            Renderer r = characters[i];
            if (r == null) { characters.RemoveAt(i); continue; }
            if (!r.isVisible) continue;
            Vector3 c = r.transform.position;
            float target = Mathf.Atan2(eye.z - c.z, eye.x - c.x) * Mathf.Rad2Deg;
            if (!turning.TryGetValue(r, out TurnState st)) { st = new TurnState(); turning[r] = st; }
            if (!st.set) { st.set = true; st.face = st.from = st.to = target; st.start = now; }
            float shown;
            if (!TurnOn) { st.face = st.from = st.to = target; shown = target; }
            else
            {
                // 12-18 always focused on you - he turns the short
                // way toward you, step by step, keeping up as you walk (no
                // falling behind unless a wait is set), and stops when you stop.
                float step = Mathf.Max(1f, TurnStep);
                for (int k = 0; k < 36 && now >= st.next; k++)
                {
                    float diff = Mathf.DeltaAngle(st.face, target);
                    if (Mathf.Abs(diff) < step * 0.5f) break;
                    st.from = Mathf.LerpAngle(st.from, st.to, TurnSnap > 0.001f ? Mathf.Clamp01((now - st.start) / TurnSnap) : 1f);
                    st.face += Mathf.Sign(diff) * Mathf.Min(step, Mathf.Abs(diff));
                    st.to = st.face; st.start = now;
                    if (TurnWait > 0.001f) st.next = now + TurnWait;
                }
                shown = Mathf.LerpAngle(st.from, st.to, TurnSnap > 0.001f ? Mathf.Clamp01((now - st.start) / TurnSnap) : 1f);
            }
            r.GetPropertyBlock(turnBlock);
            turnBlock.SetFloat("_VRFaceAngle", shown * Mathf.Deg2Rad);
            turnBlock.SetFloat("_VRChoppy", 1f);
            r.SetPropertyBlock(turnBlock);
        }
    }

    private static readonly System.Collections.Generic.HashSet<string> choppyLogged = new System.Collections.Generic.HashSet<string>();
    private static readonly System.Type NpcType = System.Type.GetType("NPC, Assembly-CSharp");
    private static readonly System.Collections.Generic.Dictionary<Renderer, bool> isCharacter = new System.Collections.Generic.Dictionary<Renderer, bool>();

    private static void Thicknesses()
    {
        if (shineBlock == null) shineBlock = new MaterialPropertyBlock();
        shiny.RemoveAll(r => r == null);
        foreach (Renderer r in shiny)
        {
            r.GetPropertyBlock(shineBlock);
            if (!shineBlock.isEmpty && shineBlock.GetFloat("_Shine") == 1f) continue;
            shineBlock.SetFloat("_Shine", 1f);
            r.SetPropertyBlock(shineBlock);
        }
        foreach (Transform gone in new List<Transform>(baseScale.Keys)) if (gone == null) baseScale.Remove(gone);
        if (block == null) block = new MaterialPropertyBlock();
        cutouts.RemoveAll(renderer => renderer == null);
        foreach (Renderer renderer in cutouts)
        {
            Thickness(renderer, out float thickness, out float layers);
            // 12-15 (a tester): no layered sides at all; Baldi is stretched
            // wider instead, as wide as the slider says (1 = normal).
            // Baldi as wide as a tester set him in Unity (Lighting Tuner ->
            // Baldi Width, 3.5); everyone else normal.
            float wide = 1f;   // nothing stretched (12-18, a tester: it made them look fat)
            // 12-15 later: the shader stretch didn't show in the headset, so
            // Baldi's own picture object is made wider instead (its original
            // width kept, so changing the slider never builds up).
            Transform t = renderer.transform;
            if (!baseScale.TryGetValue(t, out Vector3 original)) { original = t.localScale; baseScale[t] = original; }
            Vector3 want = new Vector3(original.x * wide, original.y, original.z);
            if (t.localScale != want)
            {
                t.localScale = want;
                if (wide != 1f) Debug.Log($"[Width] {t.name} under {(t.parent != null ? t.parent.name : "-")} now {want.x:0.##} wide (x{wide:0.##})");
            }
            wide = 1f;   // not in the shader too (no double stretch)
            // Depth in pixels of the picture (4 is the default) -> world units.
            float ppu = renderer is SpriteRenderer sr && sr.sprite != null ? sr.sprite.pixelsPerUnit : 32f;
            float depth = thickness / Mathf.Max(1f, ppu) * Mathf.Abs(t.lossyScale.x);
            // 12-18 (a tester): characters (anything under an NPC) turn to
            // face you in choppy steps; items and signs stay smooth.
            if (!isCharacter.TryGetValue(renderer, out bool character)) { character = NpcType != null && renderer.GetComponentInParent(NpcType) != null; isCharacter[renderer] = character; }
            float choppy = character ? 1f : 0f;
            if (character && !characters.Contains(renderer)) characters.Add(renderer);
            if (character && !choppyLogged.Contains(renderer.name)) { choppyLogged.Add(renderer.name); Debug.Log("[Choppy] " + renderer.name + " under " + (renderer.transform.parent != null ? renderer.transform.parent.name : "-")); }
            renderer.GetPropertyBlock(block);
            if (!block.isEmpty && block.GetFloat("_VRThick") == thickness && block.GetFloat("_VRLayers") == layers && block.GetFloat("_VRWide") == wide && block.GetFloat("_VRDepth") == depth && block.GetFloat("_VRChoppy") == choppy) continue;
            block.SetFloat("_VRChoppy", choppy);
            block.SetFloat("_VRDepth", depth);
            block.SetFloat("_VRThick", thickness);
            block.SetFloat("_VRLayers", layers);
            block.SetFloat("_VRWide", wide);
            renderer.SetPropertyBlock(block);
        }
    }

    // How thick each cutout's side is (a tester, 12-07): none at all for the
    // characters and things - they are flat again - except Baldi, as thick as
    // the setting below. 1 = the
    // old 1.1 inches. The pad and the hand keep their own layers (VRRig).
    public static volatile float BaldiThickness = -1f;   // -1: not read yet
    public static volatile bool ThickChanged;

    private static void Thickness(Renderer renderer, out float thickness, out float layers)
    {
        // 12-07 later: the slider is for everyone and everything now (Baldi,
        // Principal, every character, item and cut-out), starting at 7.5.
        // 12-15: the slider is Baldi's width now (see Thicknesses); no sides.
        if (BaldiThickness < 0f)
        {
            LightingTune tune = Resources.Load<LightingTune>("VR/LightingTune");
                // The saved setting.
            BaldiThickness = PlayerPrefs.GetFloat("VRBaldiThickLink", 5f);   // 5 is the default
        }
        // 0 = no layers. Nothing is stretched.
        thickness = BaldiThickness;   // every flat picture, every frame: Baldi, everyone, plants, notebooks, items (12-18)
        // Each sprite's own depth if one was set.
        string key = SpriteKey(renderer.transform);
        lock (PerSprite)
        {
            if (!seenKeys.Contains(key)) { seenKeys.Add(key); seenChanged = true; }
            if (PerSprite.TryGetValue(key, out float own)) thickness = own;
        }
        layers = 6f;
    }

    // Per-sprite depth : name -> thickness.
    public static readonly Dictionary<string, float> PerSprite = new Dictionary<string, float>();
    private static bool perSpriteLoaded;
    private static readonly HashSet<string> seenKeys = new HashSet<string>();
    private static bool seenChanged = true;
    private static string listText = "";
    public static string ListText() { lock (PerSprite) { if (seenChanged) { seenChanged = false; var b = new System.Text.StringBuilder(); var names = new List<string>(seenKeys); names.Sort(); foreach (string n in names) b.Append(n).Append('=').Append((PerSprite.TryGetValue(n, out float v) ? v : Mathf.Max(0f, BaldiThickness)).ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\n'); listText = b.ToString(); } return listText; } }
    public static void SetSprite(string name, float v) { lock (PerSprite) { PerSprite[name] = Mathf.Clamp(v, 0f, 20f); seenChanged = true; } SpriteChanged = true; ThickChanged = true; }
    public static volatile bool SpriteChanged;
    private static readonly HashSet<string> generic = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase) { "Sprite", "SpriteBase", "ItemSprite", "Pickup", "Renderer", "Visual", "" };
    private static string SpriteKey(Transform t)
    {
        Transform at = t;
        for (int up = 0; at != null && up < 4 && generic.Contains(at.name.Trim()); up++) at = at.parent;
        string n = at != null ? at.name : t.name;
        return n.Replace("(Clone)", "").Replace("=", "-").Replace("\n", " ").Trim();
    }
    private static void LoadPerSprite()   // main thread only (PlayerPrefs)
    {
        if (perSpriteLoaded) return;
        perSpriteLoaded = true;
        var d = new Dictionary<string, float>();
        foreach (string part in PlayerPrefs.GetString("VRSpriteThick", "").Split(';'))
        {
            int eq = part.LastIndexOf('=');
            if (eq > 0 && float.TryParse(part.Substring(eq + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) d[part.Substring(0, eq)] = v;
        }
        lock (PerSprite) foreach (var kv in d) if (!PerSprite.ContainsKey(kv.Key)) PerSprite[kv.Key] = kv.Value;
    }
    private static void SavePerSprite()
    {
        var b = new System.Text.StringBuilder();
        lock (PerSprite) foreach (var kv in PerSprite) b.Append(kv.Key).Append('=').Append(kv.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(';');
        PlayerPrefs.SetString("VRSpriteThick", b.ToString());
        PlayerPrefs.Save();
    }

    // Baldi himself (this code can't see the game's Baldi class): his object or
    // one just above it is named Baldi (a clone in a level: "Baldi(Clone)").
    private static bool IsBaldi(Transform t)
    {
        for (int up = 0; t != null && up < 3; up++, t = t.parent)
            if (t.name.IndexOf("baldi", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;   // "ClassicHappyBaldi" too (12-18)
        return false;
    }

    private static bool NameHasBaldi(Transform t)
    {
        for (int up = 0; t != null && up < 4; up++, t = t.parent)
            if (t.name.IndexOf("baldi", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    private static string Path(Transform t)
    {
        string p = t.name;
        for (int up = 0; t.parent != null && up < 4; up++) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }

    // Kept for next time (called on the main thread).
    private static float savedThickness = -2f;
    private static void SaveThickness()
    {
        if (BaldiThickness < 0f || BaldiThickness == savedThickness) return;
        savedThickness = BaldiThickness;
        PlayerPrefs.SetFloat("VRBaldiThickLink", BaldiThickness);
        PlayerPrefs.Save();
    }

    private static void Follow()
    {
        // No shadow for the player's body: only the pad in the left hand and
        // the right hand cast one, their own shapes on the floor below them.
        HeldShadow(ref handShadow, VRRig.HandShape, "VR/HandCursor");
        HeldShadow(ref padShadow, VRRig.PadShape, "VR/YCTP_Shape");
        for (int i = casts.Count - 1; i >= 0; i--)
        {
            Cast cast = casts[i];
            if (cast.source == null)
            {
                if (cast.shadow != null) Object.Destroy(cast.shadow.gameObject);
                casts.RemoveAt(i);
                continue;
            }
            bool showing = cast.source.enabled && cast.source.gameObject.activeInHierarchy;
            if (cast.shadow.gameObject.activeSelf != showing) cast.shadow.gameObject.SetActive(showing);
            if (!showing) continue;
            Bounds bounds = cast.source.bounds;
            // Most things never move (desks, plants): their shadows are left
            // where they are, and only moving or changing things are redone.
            SpriteRenderer spriteRenderer = cast.source as SpriteRenderer;
            if (cast.placed && bounds.center == cast.lastCentre && (spriteRenderer == null || spriteRenderer.sprite == cast.sprite)) continue;
            cast.placed = true;
            cast.lastCentre = bounds.center;
            if (cast.shaped)
            {
                Shape(cast, bounds);
                continue;
            }
            cast.shadow.position = new Vector3(bounds.center.x, cast.floor + Lift, bounds.center.z);
            cast.shadow.rotation = Quaternion.Euler(90f, 0f, 0f);
            // A solid object's shadow covers its footprint.
            cast.shadow.localScale = new Vector3(bounds.size.x * 0.95f, bounds.size.z * 0.95f, 1f);
        }
    }

    // The thing's own picture flat on the floor: its foot where the thing
    // stands, the rest stretched away from the light.
    private static void Shape(Cast cast, Bounds bounds)
    {
        SpriteRenderer spriteRenderer = cast.source as SpriteRenderer;
        Sprite sprite = spriteRenderer != null ? spriteRenderer.sprite : null;
        float width = Mathf.Max(bounds.size.x, bounds.size.z);
        float height = bounds.size.y;
        Vector3 foot = new Vector3(bounds.center.x, cast.floor + Lift, bounds.center.z);
        if (sprite != null)
        {
            Vector3 scale = cast.source.transform.lossyScale;
            float perUnit = sprite.pixelsPerUnit;
            width = sprite.rect.width / perUnit * Mathf.Abs(scale.x);
            height = sprite.rect.height / perUnit * Mathf.Abs(scale.y);
            if (cast.sprite != sprite)
            {
                // Only when the picture changes (Baldi's animations and such).
                cast.sprite = sprite;
                // Where the picture sits on its texture, from the corners the
                // game itself draws the sprite with.
                Vector2[] corners = sprite.uv;
                Vector2 low = new Vector2(1f, 1f), high = Vector2.zero;
                foreach (Vector2 corner in corners)
                {
                    low = Vector2.Min(low, corner);
                    high = Vector2.Max(high, corner);
                }
                if (corners.Length == 0) { low = Vector2.zero; high = Vector2.one; }
                if (block == null) block = new MaterialPropertyBlock();
                block.Clear();
                block.SetTexture("_MainTex", sprite.texture);
                block.SetVector("_MainTex_ST", new Vector4(high.x - low.x, high.y - low.y, low.x, low.y));
                cast.drawn.SetPropertyBlock(block);
            }
        }
        else if (cast.sprite == null && cast.source.sharedMaterial != null && cast.source.sharedMaterial.mainTexture != null)
        {
            if (block == null) block = new MaterialPropertyBlock();
            block.Clear();
            block.SetTexture("_MainTex", cast.source.sharedMaterial.mainTexture);
            block.SetVector("_MainTex_ST", new Vector4(1f, 1f, 0f, 0f));
            cast.drawn.SetPropertyBlock(block);
            cast.sprite = Placeholder;
        }
        // Cast by the nearest ceiling light (one over the middle of each 10-unit
        // tile): the shadow points away from the lamp and is longer the
        // further the thing stands from it, as under a real ceiling light.
        Vector3 lamp = new Vector3(Mathf.Floor(foot.x / Tile) * Tile + Tile * 0.5f, 0f, Mathf.Floor(foot.z / Tile) * Tile + Tile * 0.5f);
        Vector3 fromLamp = new Vector3(foot.x - lamp.x, 0f, foot.z - lamp.z);
        Vector3 away = fromLamp.magnitude > 0.3f ? fromLamp.normalized : Away.normalized;
        float spread = fromLamp.magnitude / Mathf.Max(CeilingHeight - height * 0.5f, 2f);
        float length = height * Mathf.Clamp(spread, MinLength, MaxLength);
        cast.shadow.position = foot + away * (length * 0.5f);
        cast.shadow.rotation = Quaternion.LookRotation(Vector3.down, away);
        cast.shadow.localScale = new Vector3(width, length, 1f);
    }

    // Marks a shadow whose picture has been given once and never changes.
    private static Sprite placeholder;
    private static Sprite Placeholder => placeholder != null ? placeholder : (placeholder = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero));

    private static bool IsLocker(Transform part)
    {
        for (; part != null; part = part.parent)
        {
            string name = part.name;
            if (name.IndexOf("locker", System.StringComparison.OrdinalIgnoreCase) >= 0
                && name.IndexOf("blocker", System.StringComparison.OrdinalIgnoreCase) < 0) return true;
        }
        return false;
    }

    private static readonly Vector3[] Sides = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };

    private static bool AgainstWall(Renderer renderer, Bounds bounds)
    {
        Transform own = renderer.transform.root;
        foreach (Vector3 side in Sides)
        {
            float reach = Mathf.Abs(Vector3.Dot(bounds.extents, side)) + 0.6f;
            if (Physics.Raycast(bounds.center, side, out RaycastHit hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.transform.root != own) return true;
        }
        return false;
    }

    // A held thing's shadow: its picture's outline straight down on the floor
    // below it, the size and turn of the thing as seen from above.
    private static void HeldShadow(ref MeshRenderer shadow, RectTransform held, string picture)
    {
        if (shapeMaterial == null || root == null) return;
        if (shadow == null)
        {
            GameObject made = new GameObject("Held Shadow", typeof(MeshFilter), typeof(MeshRenderer));
            made.transform.SetParent(root.transform, false);
            made.GetComponent<MeshFilter>().sharedMesh = quad;
            shadow = made.GetComponent<MeshRenderer>();
            shadow.sharedMaterial = shapeMaterial;
            shadow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Texture2D art = Resources.Load<Texture2D>(picture);
            if (block == null) block = new MaterialPropertyBlock();
            block.Clear();
            if (art != null) block.SetTexture("_MainTex", art);
            block.SetVector("_MainTex_ST", new Vector4(1f, 1f, 0f, 0f));
            shadow.SetPropertyBlock(block);
        }
        bool showing = held != null && held.gameObject.activeInHierarchy;
        if (shadow.gameObject.activeSelf != showing) shadow.gameObject.SetActive(showing);
        if (!showing) return;
        held.GetWorldCorners(heldCorners);
        // Corners 0..3: bottom left, top left, top right, bottom right.
        float floor = Physics.Raycast(held.position, Vector3.down, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : SchoolFloor;
        Vector3 bottomLeft = Flat(heldCorners[0]), topLeft = Flat(heldCorners[1]), bottomRight = Flat(heldCorners[3]);
        Vector3 across = bottomRight - bottomLeft;
        Vector3 up = topLeft - bottomLeft;
        Vector3 centre = Flat((heldCorners[0] + heldCorners[2]) * 0.5f);
        shadow.transform.position = new Vector3(centre.x, floor + Lift, centre.z);
        Vector3 facing = up.sqrMagnitude > 0.0001f ? up.normalized : Vector3.forward;
        shadow.transform.rotation = Quaternion.LookRotation(Vector3.down, facing);
        shadow.transform.localScale = new Vector3(Mathf.Max(across.magnitude, 0.05f), Mathf.Max(up.magnitude, 0.05f), 1f);
    }

    private static readonly Vector3[] heldCorners = new Vector3[4];

    private static Vector3 Flat(Vector3 point) => new Vector3(point.x, 0f, point.z);
}
