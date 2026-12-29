using System.Collections.Generic;
using UnityEngine;

// RTX-style extras (12-18, a tester: "light beams" + "character shadows"),
// Mac only:
//  - a soft hazy cone of light under every ceiling lamp (BaldiBeam)
//  - a soft shadow on the floor under every character, stretched away from
//    the nearest lamp (BaldiBlob)
public static class LightBeams
{
    private static void ClearOutdoors()
    {
        for (int k = 0; k < 4; k++) Shader.SetGlobalVector("_BaldiOut" + k, Vector4.zero);
        Shader.SetGlobalFloat("_BaldiLampMapOn", 0f);   // pools everywhere until the lamps are found
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        Shader.SetGlobalFloat("_BaldiSunOn", 0f);
        ClearOutdoors();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (a, b) => { Shader.SetGlobalFloat("_BaldiSunOn", 0f); ClearOutdoors(); };
        if (!Smooth.On) return;
        GameObject go = new GameObject("Light Beams + Shadows");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Runner>();
    }

    private static readonly System.Type NpcType = System.Type.GetType("NPC, Assembly-CSharp");

    private class Runner : MonoBehaviour
    {
        private Material beamMat, blobMat, sunMat;
        private Mesh cone, quad;
        private float nextScan;
        private readonly HashSet<int> lit = new HashSet<int>();
        private readonly List<Vector3> lamps = new List<Vector3>();
        private readonly Dictionary<Component, Transform> blobs = new Dictionary<Component, Transform>();

        private void Update()
        {
            if (beamMat == null)
            {
                Shader b = Resources.Load<Shader>("VR/BaldiBeam"), s = Resources.Load<Shader>("VR/BaldiBlob");
                if (b == null || s == null) { enabled = false; Debug.Log("[Beams] shaders missing"); return; }
                beamMat = new Material(b);
                blobMat = new Material(s);
                sunMat = new Material(b);
                sunMat.SetColor("_Color", new Color(1f, 0.88f, 0.62f, 1f));   // warm sunlight
                sunMat.SetFloat("_Strength", 0.07f);   // 12-19 later: split into several rays, softer
                sunMat.SetFloat("_Fall", 0.7f);
                cone = MakeCone(24);
                quad = MakeQuad();
            }
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 3f;
                ScanLamps();
                if (sunDirty) { sunDirty = false; BuildSun(); }
                if (NpcType != null)
                    foreach (Object o in Object.FindObjectsOfType(NpcType))
                    {
                        Component npc = o as Component;
                        if (npc != null && !blobs.ContainsKey(npc)) blobs[npc] = MakeBlob();
                    }
            }
            UpdateBlobs();
        }

        private void ScanLamps()
        {
            int added = 0;
            if (outdoors == null || outdoors.Count == 0) { outdoors = null; IsOutside(Vector3.zero); }
            foreach (Renderer r in Object.FindObjectsOfType<Renderer>())
            {
                if (r == null || lit.Contains(r.GetInstanceID())) continue;
                string n = r.gameObject.name;
                Transform p = r.transform.parent;
                if (r is MeshRenderer && !(r.transform is RectTransform) && (n.Contains("Window") || (p != null && p.name.Contains("Window"))))
                {
                    lit.Add(r.GetInstanceID());
                    Shine(r, 0.6f);   // 12-19: shiny glass
                    if (AddSunShaft(r, false)) added++;
                    continue;
                }
                // 12-19 later: doors get a little metal shine, and sun through
                // the ones that open to outside (the yellow doors)
                if (r is MeshRenderer && !(r.transform is RectTransform) && (n.Contains("Door") || (p != null && p.name.Contains("Door"))))
                {
                    lit.Add(r.GetInstanceID());
                    Shine(r);
                    FloorShadow(r);
                    if (AddSunShaft(r, true)) added++;
                    continue;
                }
                if (r is MeshRenderer && (n.Contains("Locker") || (p != null && p.name.Contains("Locker"))
                    || n.Contains("Desk") || n.Contains("Chair") || n.Contains("Table") || n.Contains("Machine")
                    || (p != null && (p.name.Contains("Desk") || p.name.Contains("Chair") || p.name.Contains("Table") || p.name.Contains("Machine")))))
                {
                    lit.Add(r.GetInstanceID());
                    FloorShadow(r);
                    continue;
                }
                if (r is MeshRenderer && n == "Bus")
                {
                    lit.Add(r.GetInstanceID());
                    Shine(r, 0.6f);   // 12-19: shiny bus paint
                    continue;
                }
                bool lamp = n.Contains("FluorescentLight") || n.Contains("HangingLight") || (p != null && (p.name.Contains("FluorescentLight") || p.name.Contains("HangingLight")));
                if (!lamp) continue;
                lit.Add(r.GetInstanceID());
                Bounds bb = r.bounds;
                Vector3 top = new Vector3(bb.center.x, bb.min.y, bb.center.z);
                foreach (Vector3 l in lamps) if ((l - top).sqrMagnitude < 4f) { top = Vector3.positiveInfinity; break; }
                if (float.IsInfinity(top.x)) continue;
                float floor = Physics.Raycast(top + Vector3.down * 0.2f, Vector3.down, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
                float height = Mathf.Max(top.y - floor, 1f);
                GameObject beam = new GameObject("Light Beam");
                beam.transform.SetParent(r.transform.root, true);
                beam.transform.position = top;
                beam.transform.localScale = new Vector3(1f, height, 1f);
                beam.AddComponent<MeshFilter>().sharedMesh = cone;
                MeshRenderer mr = beam.AddComponent<MeshRenderer>();
                mr.sharedMaterial = beamMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                lamps.Add(top);
                lampBeams.Add((top, mr));
                added++;
            }
            if (added > 0) BuildLampMap();
            if (added > 0) Debug.Log("[Beams] " + added + " light beams + sun shafts added (" + lamps.Count + " lamps, " + windows.Count + " windows/doors looked at, " + sunWindows.Count + " sunny, " + patches + " sun patches, " + floorShadows + " floor shadows, " + dustClouds + " dust clouds, " + shinyDoors + " shiny door parts)");
        }

        // Sunlight through a window (12-19, a tester: "shouldn't you be able
        // to see some of the light coming from out there"): a slanted shaft
        // the size of the window, angled down into the room until the floor.
        private MaterialPropertyBlock doorBlock;
        private void Shine(Renderer r, float amount = 0.3f)
        {
            bool any = false;
            foreach (Material m in r.sharedMaterials) if (m != null && m.HasProperty("_Shine")) any = true;
            if (!any) return;
            if (doorBlock == null) doorBlock = new MaterialPropertyBlock();
            r.GetPropertyBlock(doorBlock);
            doorBlock.SetFloat("_Shine", amount);   // doors 0.3 "metally, but not much", windows 0.6 (lockers are 1)
            r.SetPropertyBlock(doorBlock);
            shinyDoors++;
        }
        private int shinyDoors;

        // Outside = inside one of the outdoor areas (Room.._Outdoors..).
        private List<Bounds> outdoors;
        private bool IsOutside(Vector3 at)
        {
            if (outdoors == null)
            {
                outdoors = new List<Bounds>();
                foreach (Transform t in Object.FindObjectsOfType<Transform>())
                {
                    if (!t.name.Contains("Outdoors") || (t.parent != null && t.parent.name.Contains("Outdoors"))) continue;
                    bool any = false; Bounds b = new Bounds();
                    foreach (Renderer rr in t.GetComponentsInChildren<Renderer>())
                    {
                        if (rr.bounds.size.x > 200f || rr.bounds.size.z > 200f) continue;
                        if (!any) { b = rr.bounds; any = true; } else b.Encapsulate(rr.bounds);
                    }
                    if (any) outdoors.Add(b);
                }
                Debug.Log("[Sun] " + outdoors.Count + " outdoor areas");
                for (int k = 0; k < 4; k++)
                    Shader.SetGlobalVector("_BaldiOut" + k, k < outdoors.Count ? new Vector4(outdoors[k].min.x, outdoors[k].min.z, outdoors[k].max.x, outdoors[k].max.z) : Vector4.zero);
            }
            foreach (Bounds b in outdoors)
                if (at.x > b.min.x + 0.5f && at.x < b.max.x - 0.5f && at.z > b.min.z + 0.5f && at.z < b.max.z - 0.5f) return true;
            return false;
        }

        private bool AddSunShaft(Renderer r, bool door)
        {
            Bounds bb = r.bounds;
            if (door)
            {
                // a door's sunlight comes only through its little windows (the
                // yellow swing doors have one in each half, upper middle)
                if (bb.size.y < 3f) return false;
                float top = bb.min.y + bb.size.y * 0.78f, bot = bb.min.y + bb.size.y * 0.47f;
                bb = new Bounds(new Vector3(bb.center.x, (top + bot) * 0.5f, bb.center.z), new Vector3(bb.size.x, top - bot, bb.size.z));
            }
            if (bb.size.y < 1f || bb.center.y < 1f) return false;
            bool alongX = bb.size.x >= bb.size.z;          // the window lies along x: light goes along z
            Vector3 normal = alongX ? Vector3.forward : Vector3.right;
            // Which side is outdoors: the school's own room map (_LightMap, one
            // pixel per 10-unit tile) is dark outside the school. Sunlight only
            // comes in from an outside side; windows between two rooms get none.
            Vector3 side1 = bb.center + normal * 5f, side2 = bb.center - normal * 5f;
            float l1 = TileLight(side1), l2 = TileLight(side2);
            bool out1 = l1 < 0.02f || IsOutside(side1), out2 = l2 < 0.02f || IsOutside(side2);
            foreach (Vector3 done in windows) if ((done - bb.center).sqrMagnitude < 1f) return false;
            windows.Add(bb.center);
            if (out1 == out2) { if (shaftsLogged++ < 4) Debug.Log($"[Beams] window at {bb.center}: sides {l1:F2} / {l2:F2}, not an outside window"); return false; }
            Vector3 inward = out1 ? -normal : normal;
            sunWindows.Add((bb.center, inward));
            sunDirty = true;
            float width = Mathf.Max(bb.size.x, bb.size.z), height = bb.size.y;
            Vector3 along = alongX ? Vector3.right : Vector3.forward;
            Vector3 dir = (inward + Vector3.down * 0.75f).normalized;   // the sun is high
            float bottom = bb.min.y;
            float length = Mathf.Clamp(bottom / Mathf.Max(0.05f, -dir.y) + height * 0.6f, 4f, 20f);
            Vector3 c = new Vector3(bb.center.x, bb.center.y, bb.center.z);
            // 12-19 later ("spread out and lively"): several thin rays across the
            // window, each its own brightness and shimmer, fanning out a little
            int rays = Mathf.Clamp(Mathf.RoundToInt(width / 0.9f), 4, 9);
            var rnd = new System.Random((int)(bb.center.x * 73 + bb.center.z * 131));
            Vector3 a = along * (width * 0.5f), up = Vector3.up * (height * 0.5f);
            for (int k = 0; k < rays; k++)
            {
                float u0 = (k + 0.15f + (float)rnd.NextDouble() * 0.2f) / rays, u1 = (k + 0.65f + (float)rnd.NextDouble() * 0.3f) / rays;
                if (door)
                {
                    // two windows: across 0.19-0.36 and 0.64-0.81 of the door
                    int wnd = k % 2, sub = k / 2, subs = (rays + 1) / 2;
                    float w0 = wnd == 0 ? 0.19f : 0.64f, w1 = w0 + 0.17f;
                    u0 = w0 + (w1 - w0) * (sub + 0.1f) / subs; u1 = w0 + (w1 - w0) * (sub + 0.9f) / subs;
                }
                float mid = (u0 + u1) * 0.5f - 0.5f, half = (u1 - u0) * 0.5f;
                Vector3 rc = c + a * 2f * mid;
                Vector3 rd = dir * length + a * 2f * mid * 0.35f;   // fan out
                float bright = 0.5f + (float)rnd.NextDouble() * 0.8f, phase = (float)rnd.NextDouble() * 10f;
                GameObject g = new GameObject("Sun Ray");
                g.transform.SetParent(r.transform.root, true);
                g.transform.position = Vector3.zero;
                g.AddComponent<MeshFilter>().sharedMesh = MakeShaft(rc, a * 2f * half, up * (0.85f + 0.15f * (float)rnd.NextDouble()), rd, new Vector2(bright, phase));
                MeshRenderer mr = g.AddComponent<MeshRenderer>();
                mr.sharedMaterial = sunMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            if (door)
            {
                AddSunPatch(r, c - along * (width * 0.225f), inward, dir, along, width * 0.17f, height);
                AddSunPatch(r, c + along * (width * 0.225f), inward, dir, along, width * 0.17f, height);
            }
            else AddSunPatch(r, c, inward, dir, along, width, height);
            return true;
        }
        // 12-19 (a tester picked these): soft dark contact shadow on the
        // floor under lockers and doors, and dust floating in the light.
        private readonly List<Vector3> shadowed = new List<Vector3>();
        private int floorShadows, dustClouds;
        private void FloorShadow(Renderer r)
        {
            if (blobMat == null) return;
            Bounds b = r.bounds;
            if (b.size.y < 1f || b.min.y > 1f || b.size.x > 40f || b.size.z > 40f) return;
            foreach (Vector3 d in shadowed) if ((d - b.center).sqrMagnitude < 0.5f) return;
            shadowed.Add(b.center);
            float floor = Physics.Raycast(new Vector3(b.center.x, b.min.y + 0.5f, b.center.z), Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : b.min.y;
            GameObject g = new GameObject("Floor Shadow");
            g.transform.SetParent(r.transform.root, true);
            g.transform.position = new Vector3(b.center.x, floor + 0.02f, b.center.z);
            g.transform.localScale = new Vector3(b.size.x + 1.6f, 1f, b.size.z + 1.6f);
            g.AddComponent<MeshFilter>().sharedMesh = quad;
            MeshRenderer mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = shadowMat != null ? shadowMat : (shadowMat = MakeShadowMat());
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            floorShadows++;
        }
        private Material shadowMat;
        private Material MakeShadowMat() { Material m = new Material(blobMat); m.SetFloat("_Dark", 0.32f); return m; }

        private Material dustMat;
        private void AddDust(Transform root, Vector3 at, Vector3 size, int count, Color color)
        {
            if (dustMat == null) { Shader ds = Resources.Load<Shader>("VR/BaldiDust"); if (ds == null) return; dustMat = new Material(ds); }
            GameObject g = new GameObject("Dust");
            g.transform.SetParent(root, true);
            g.transform.position = at;
            ParticleSystem ps = g.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = true; main.prewarm = true;
            main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.075f);
            main.startColor = color;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.002f;
            var em = ps.emission; em.rateOverTime = count / 8f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = size;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.08f; noise.frequency = 0.25f; noise.scrollSpeed = 0.1f;
            var fade = ps.colorOverLifetime; fade.enabled = true;
            Gradient gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            fade.color = gr;
            ParticleSystemRenderer pr = g.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = dustMat;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            ps.Play();
            dustClouds++;
        }

        private Material patchMat;
        // The window-shaped patch of sun where its light lands (floor or wall).
        private void AddSunPatch(Renderer r, Vector3 c, Vector3 inward, Vector3 dir, Vector3 along, float width, float height)
        {
            if (patchMat == null) { Shader ps = Resources.Load<Shader>("VR/BaldiSunPatch"); if (ps == null) return; patchMat = new Material(ps); }
            Vector3 from = c + inward * 0.4f;
            Vector3 point, nrm;
            if (Physics.Raycast(from, dir, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore) && hit.distance > 0.5f) { point = hit.point; nrm = hit.normal; }
            else { float t = from.y / Mathf.Max(0.05f, -dir.y); point = from + dir * t; point.y = 0f; nrm = Vector3.up; }
            Vector3 side = Vector3.ProjectOnPlane(along, nrm).normalized;
            Vector3 run = Vector3.Cross(nrm, side).normalized;
            if (Vector3.Dot(run, Vector3.ProjectOnPlane(dir, nrm)) < 0f) run = -run;
            // the window's height stretched out along where the light falls
            float slant = Mathf.Abs(Vector3.Dot(dir, nrm));
            float len = Mathf.Clamp(height * Mathf.Sqrt(Mathf.Max(0f, 1f - slant * slant)) / Mathf.Max(0.3f, slant), height * 0.6f, height * 2.5f);
            Vector3 p0 = point + nrm * 0.03f;
            Vector3 hw = side * (width * 0.5f), hl = run * (len * 0.5f);
            Mesh m = new Mesh { name = "Sun Patch" };
            m.SetVertices(new List<Vector3> { p0 - hw - hl, p0 + hw - hl, p0 + hw + hl, p0 - hw + hl });
            m.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            m.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            m.RecalculateBounds();
            GameObject g = new GameObject("Sun Patch");
            g.transform.SetParent(r.transform.root, true);
            g.transform.position = Vector3.zero;
            g.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = patchMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            patches++;
        }
        private int patches;
        // 12-19 (a tester): a few lamps flicker now and then.
        // 12-19 (a tester: "light pools only where there's an actual
        // light"): a 128x128 map of the 10x10 squares, 1 where a real ceiling
        // lamp hangs, for the shader's light pools and lamp shine.
        private Texture2D lampMap;
        private void BuildLampMap()
        {
            if (lampMap == null) lampMap = new Texture2D(128, 128, TextureFormat.R8, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Lamp Map" };
            Color32[] px = new Color32[128 * 128];
            int count = 0;
            foreach (Vector3 l in lamps)
            {
                int x = Mathf.FloorToInt(l.x / 10f), z = Mathf.FloorToInt(l.z / 10f);
                if (x < 0 || z < 0 || x > 127 || z > 127) continue;
                px[z * 128 + x] = new Color32(255, 255, 255, 255);
                count++;
            }
            lampMap.SetPixels32(px);
            lampMap.Apply(false);
            Shader.SetGlobalTexture("_BaldiLampMap", lampMap);
            Shader.SetGlobalFloat("_BaldiLampMapOn", count > 0 ? 1f : 0f);
            Debug.Log("[Lamps] light pools under " + count + " real lamps only");
        }

        private readonly List<(Vector3 at, MeshRenderer beam)> lampBeams = new List<(Vector3, MeshRenderer)>();
        private int[] flickers;
        private float[] burstEnd, nextBurst;
        private MaterialPropertyBlock flickBlock;
        private void Flicker()
        {
            if (lampBeams.RemoveAll(l => l.beam == null) > 0)
            {
                flickers = null;
                for (int k = 0; k < 3; k++) Shader.SetGlobalVector("_BaldiFlick" + k, Vector4.zero);
            }
            if (lampBeams.Count < 6) return;
            if (flickers == null)
            {
                var rnd = new System.Random(20261219);
                flickers = new int[3]; burstEnd = new float[3]; nextBurst = new float[3];
                for (int k = 0; k < 3; k++) { flickers[k] = rnd.Next(lampBeams.Count); nextBurst[k] = Time.time + 2f + k * 3f; }
                flickBlock = new MaterialPropertyBlock();
                Debug.Log("[Flicker] 3 lamps flicker");
            }
            for (int k = 0; k < 3; k++)
            {
                var (at, beam) = lampBeams[flickers[k]];
                if (beam == null) continue;
                float dim = 0f;
                if (Time.time > nextBurst[k]) { burstEnd[k] = Time.time + Random.Range(0.4f, 1.6f); nextBurst[k] = burstEnd[k] + Random.Range(3f, 9f); }
                if (Time.time < burstEnd[k]) dim = Mathf.PerlinNoise(Time.time * 18f, k * 7.3f) > 0.5f ? Random.Range(0.45f, 0.75f) : 0f;
                Shader.SetGlobalVector("_BaldiFlick" + k, new Vector4(at.x, at.y, at.z, dim));
                beam.GetPropertyBlock(flickBlock);
                flickBlock.SetFloat("_Strength", 0.16f * (1f - dim * 1.2f));
                beam.SetPropertyBlock(flickBlock);
            }
        }
        private int shaftsLogged;
        private readonly List<Vector3> windows = new List<Vector3>();
        private Texture2D roomMap;
        private readonly List<(Vector3 at, Vector3 inward)> sunWindows = new List<(Vector3, Vector3)>();
        private bool sunDirty;
        private Texture2D sunMap;

        // How sunny each tile is: strong just inside an outside window, fading
        // over a few tiles, only within the same room (same room-map colour).
        private void BuildSun()
        {
            if (roomMap == null || sunWindows.Count == 0) return;
            int w = roomMap.width, h = roomMap.height;
            float[] sun = new float[w * h];
            Color[] rooms = roomMap.GetPixels();
            foreach (var (at, inward) in sunWindows)
            {
                Vector3 seed = at + inward * 5f;
                int sx = Mathf.FloorToInt(seed.x / 10f), sz = Mathf.FloorToInt(seed.z / 10f);
                if (sx < 0 || sz < 0 || sx >= w || sz >= h) continue;
                Color room = rooms[sz * w + sx];
                for (int z = Mathf.Max(0, sz - 5); z <= Mathf.Min(h - 1, sz + 5); z++)
                    for (int x = Mathf.Max(0, sx - 5); x <= Mathf.Min(w - 1, sx + 5); x++)
                    {
                        Color c = rooms[z * w + x];
                        if (Mathf.Abs(c.r - room.r) + Mathf.Abs(c.g - room.g) + Mathf.Abs(c.b - room.b) > 0.04f) continue;
                        // further in the light's direction reaches further
                        Vector2 d = new Vector2(x - sx, z - sz);
                        float into = Vector2.Dot(d, new Vector2(inward.x, inward.z));
                        float across = (d - new Vector2(inward.x, inward.z) * into).magnitude;
                        float v = Mathf.Exp(-(Mathf.Max(0f, into) / 3.5f + Mathf.Max(0f, -into) * 1.5f + across / 2.5f));
                        sun[z * w + x] = Mathf.Max(sun[z * w + x], v);
                    }
            }
            Color[] px = new Color[w * h];
            int sunny = 0;
            for (int i = 0; i < px.Length; i++) { px[i] = new Color(sun[i], 0, 0, 1); if (sun[i] > 0.3f) sunny++; }
            if (sunMap == null || sunMap.width != w || sunMap.height != h)
            {
                sunMap = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            }
            sunMap.SetPixels(px);
            sunMap.Apply();
            Shader.SetGlobalTexture("_BaldiSun", sunMap);
            Shader.SetGlobalVector("_BaldiSunST", new Vector4(1f / (w * 10f), 1f / (h * 10f), 0, 0));
            Shader.SetGlobalFloat("_BaldiSunOn", 1f);
            Debug.Log($"[Sun] {sunWindows.Count} outside windows, {sunny} sunny tiles");
        }

        private float TileLight(Vector3 at)
        {
            if (roomMap == null)
                foreach (Renderer r in Object.FindObjectsOfType<Renderer>())
                {
                    Material m = r.sharedMaterial;
                    if (m != null && m.HasProperty("_LightMap") && m.GetTexture("_LightMap") is Texture2D t && t.isReadable && t.width > 1) { roomMap = t; break; }
                }
            if (roomMap == null) return 1f;
            int x = Mathf.FloorToInt(at.x / 10f), z = Mathf.FloorToInt(at.z / 10f);
            if (x < 0 || z < 0 || x >= roomMap.width || z >= roomMap.height) return 0f;
            return roomMap.GetPixel(x, z).maxColorComponent;
        }

        // a box from the window rectangle (centre c, half sizes a and b) pushed along d
        private static Mesh MakeShaft(Vector3 c, Vector3 a, Vector3 b, Vector3 d, Vector2 ray)
        {
            Vector3[] q = { c - a - b, c + a - b, c + a + b, c - a + b };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                Vector3 p0 = q[i], p1 = q[(i + 1) % 4];
                Vector3 side = Vector3.Cross(p1 - p0, d).normalized;
                int k = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p0 + d); v.Add(p1 + d);
                for (int j = 0; j < 4; j++) n.Add(side);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1));
                t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
            }
            Mesh m = new Mesh { name = "Sun Shaft" };
            var uv2 = new List<Vector2>(); for (int j = 0; j < v.Count; j++) uv2.Add(ray);
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, uv2); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        private Transform MakeBlob()
        {
            GameObject g = new GameObject("Character Shadow");
            g.AddComponent<MeshFilter>().sharedMesh = quad;
            MeshRenderer mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = blobMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        private void UpdateBlobs()
        {
            List<Component> gone = null;
            foreach (var kv in blobs)
            {
                Component npc = kv.Key;
                Transform blob = kv.Value;
                if (npc == null || blob == null) { (gone ??= new List<Component>()).Add(npc); if (blob != null) Destroy(blob.gameObject); continue; }
                bool show = npc.gameObject.activeInHierarchy;
                SpriteRenderer sprite = show ? npc.GetComponentInChildren<SpriteRenderer>() : null;
                show = sprite != null && sprite.enabled && sprite.gameObject.activeInHierarchy;
                blob.gameObject.SetActive(show);
                if (!show) continue;
                Vector3 at = npc.transform.position;
                float floor = Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
                // stretched away from the nearest lamp, more the further off it is
                Vector2 away = Vector2.zero;
                float best = 1e9f;
                foreach (Vector3 l in lamps)
                {
                    Vector2 d = new Vector2(at.x - l.x, at.z - l.z);
                    if (d.sqrMagnitude < best) { best = d.sqrMagnitude; away = d; }
                }
                float width = Mathf.Clamp(sprite.bounds.size.x, 1.5f, 6f) * 0.9f;
                float stretch = 1f + Mathf.Clamp(Mathf.Sqrt(best) / 6f, 0f, 1.2f);
                Vector3 dir = away.sqrMagnitude > 0.01f ? new Vector3(away.x, 0f, away.y).normalized : Vector3.forward;
                blob.position = new Vector3(at.x, floor + 0.02f, at.z) + dir * (width * (stretch - 1f) * 0.45f);
                blob.rotation = Quaternion.LookRotation(dir, Vector3.up);
                blob.localScale = new Vector3(width, 1f, width * stretch);
            }
            if (gone != null) foreach (Component c in gone) blobs.Remove(c);
        }

        // open cone: radius 1.1 at the lamp, 3.6 at the floor, 1 unit tall (scaled)
        private static Mesh MakeCone(int sides)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * 1.1f); v.Add(d * 3.6f + Vector3.down);
                n.Add(d); n.Add(d);
                uv.Add(new Vector2(i / (float)sides, 0f)); uv.Add(new Vector2(i / (float)sides, 1f));
                if (i < sides) { int k = i * 2; t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
            }
            Mesh m = new Mesh { name = "Beam Cone" };

            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.bounds = new Bounds(Vector3.down * 0.5f, new Vector3(8f, 1.2f, 8f));
            return m;
        }

        private static Mesh MakeQuad()
        {
            Mesh m = new Mesh { name = "Shadow Quad" };
            m.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
