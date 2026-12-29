using UnityEngine;

// Real floor reflections (a tester, 12-18), in every lighting but Normal
// (off) - drawing the school twice is heavy for the Quest. A second camera stands
// where the player's eyes would be if mirrored under the floor, looking the
// mirrored way, and draws the school into a small picture each frame. The
// floors (BaldiCommon.cginc, BaldiReflect) look up the spot in that picture
// that lies on the same line from that camera, which is exactly what a mirror
// on the floor would show there.
public static class FloorReflection
{
    private const float FloorHeight = 0f;   // the school's floor
    private static int Size => Smooth.On ? 1024 : 512;   // sharper on the Mac (12-18)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        Shader.SetGlobalFloat("_BaldiReflectOn", 0f);
        // Anti-aliasing (12-18, a tester): smooth edges instead of jagged
        // lines, 4 samples a pixel (cheap on the Quest's chip).
        QualitySettings.antiAliasing = 4;
        GameObject runner = new GameObject("Floor Reflection");
        Object.DontDestroyOnLoad(runner);
        runner.AddComponent<Runner>();
    }

    // 12-18 ("reflections skewed off to the side"): last of everything, after
    // the game camera and third person (10000) have moved the camera this
    // frame - it used to mirror last frame's eye, so things slid sideways.
    [DefaultExecutionOrder(30000)]
    private class Runner : MonoBehaviour
    {
        private Camera mirror;
        private RenderTexture picture;

        private void LateUpdate()
        {
            // 12-18: in every lighting but Normal (off), not just High Graphics.
            bool high = !(Mathf.RoundToInt(Shader.GetGlobalFloat("_BaldiLightMode")) == 0) && !(Shader.GetGlobalFloat("_BaldiLite") > 0.5f);   // 12-19: off in VR (lag)   // 12-19: not in Normal (plain old Baldi)
            Camera source = VRRig.InFullVR && VRRig.Eyes != null ? VRRig.Eyes : SchoolCamera();
            bool school = source != null && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Game";
            if (!high || !school)
            {
                if (Time.frameCount % 600 == 0) Debug.Log($"[Reflect] off: high {high}, source {(source != null ? source.name : "none")}, scene {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
                Shader.SetGlobalFloat("_BaldiReflectOn", 0f);
                return;
            }
            if (picture == null)
            {
                picture = new RenderTexture(Size, Size, 16, RenderTextureFormat.ARGB32) { name = "Floor Reflection" };
                picture.Create();
            }
            if (mirror == null)
            {
                mirror = new GameObject("Floor Reflection Camera").AddComponent<Camera>();
                mirror.transform.SetParent(transform, false);
                mirror.enabled = false;
                mirror.stereoTargetEye = StereoTargetEyeMask.None;
                mirror.allowMSAA = false;
                mirror.allowHDR = false;
            }
            Transform eye = source.transform;
            // The eye mirrored under the floor, looking the mirrored way.
            Vector3 p = eye.position;
            Vector3 f = eye.forward, u = eye.up;
            mirror.transform.position = new Vector3(p.x, 2f * FloorHeight - p.y, p.z);
            mirror.transform.rotation = Quaternion.LookRotation(new Vector3(f.x, -f.y, f.z), new Vector3(u.x, -u.y, u.z));
            mirror.fieldOfView = Mathf.Max(source.fieldOfView, 100f);   // wide enough for the headset's view
            mirror.aspect = 1f;
            mirror.nearClipPlane = 0.1f;
            mirror.farClipPlane = Mathf.Min(source.farClipPlane, 60f);   // only nearby things (12-18: not the bus outside)
            mirror.clearFlags = CameraClearFlags.SolidColor;
            mirror.backgroundColor = Color.black;
            // The school only: not the floating HUD, menus or the pad.
            // 12-18 (a tester: "give Baldi and all the other ones
            // reflections"): the characters are drawn by the game's separate
            // BillboardCamera, so its layers are added to the mirror too.
            int characters = 1 << 9;
            foreach (Camera c in Camera.allCameras)
                if (c != null && c.name == "BillboardCamera") characters |= c.cullingMask;
            mirror.cullingMask = (source.cullingMask | characters) & ~(1 << 5) & ~(1 << 26);
            mirror.targetTexture = picture;
            // Things below the floor are never drawn (the camera is under it).
            // 12-18 ("character reflections skewed to the side"): a TRUE mirror
            // (flipped up-down only). The upside-down camera used before also
            // swapped left and right, so flat characters were drawn flipped
            // round their pivot - off to one side of where they stand.
            Matrix4x4 eyeView = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * eye.worldToLocalMatrix;
            Matrix4x4 flip = Matrix4x4.TRS(new Vector3(0f, 2f * FloorHeight, 0f), Quaternion.identity, new Vector3(1f, -1f, 1f));
            mirror.worldToCameraMatrix = eyeView * flip;
            mirror.ResetProjectionMatrix();   // fresh each frame, then cut at the floor
            Vector4 plane = new Vector4(0f, 1f, 0f, -FloorHeight);
            Vector4 clip = Matrix4x4.Transpose(Matrix4x4.Inverse(mirror.worldToCameraMatrix)) * plane;
            mirror.projectionMatrix = mirror.CalculateObliqueMatrix(clip);
            Shader.SetGlobalFloat("_BaldiReflectOn", 0f);   // the mirror's picture has no reflections in it (12-18: they bounced)
            GL.invertCulling = true;   // a mirror turns faces inside out
            mirror.Render();
            GL.invertCulling = false;
            Matrix4x4 vp = mirror.projectionMatrix * mirror.worldToCameraMatrix;   // the shader turns it into picture coordinates (0-1, bottom left)
            Shader.SetGlobalTexture("_BaldiReflect", picture);
            Shader.SetGlobalMatrix("_BaldiReflectVP", vp);
            Shader.SetGlobalFloat("_BaldiReflectOn", 1f);
            UpdateRoom(source);
            if (!logged) { logged = true; Debug.Log($"[Reflect] on: from {source.name}, mask {mirror.cullingMask}, at {mirror.transform.position}"); }
        }

        private bool logged;

        // The camera that draws the school (not the HUD's overlay camera, which
        // Camera.main found first): drawing the Default layer, to the screen.
        private Camera SchoolCamera()
        {
            Camera best = null;
            foreach (Camera c in Camera.allCameras)
            {
                if (c == mirror || c.targetTexture != null || (c.cullingMask & 1) == 0) continue;
                if (best == null || c.depth < best.depth) best = c;
            }
            return best;
        }

        // Reflections on everything else (walls, ceilings, lockers, desks,
        // doors - 12-18): a 360 picture of the room round the player, one side
        // of it redrawn each frame (so all six every 6 frames), small and
        // without the characters, for every shiny surface to reflect.
        private Camera roomCam;
        private RenderTexture room;
        private int face;

        private void UpdateRoom(Camera source)
        {
            if (room == null)
            {
                room = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32) { dimension = UnityEngine.Rendering.TextureDimension.Cube, name = "Room Reflection" };
                room.Create();
            }
            if (roomCam == null)
            {
                roomCam = new GameObject("Room Reflection Camera").AddComponent<Camera>();
                roomCam.transform.SetParent(transform, false);
                roomCam.enabled = false;
                roomCam.stereoTargetEye = StereoTargetEyeMask.None;
                roomCam.allowMSAA = false;
                roomCam.allowHDR = false;
                roomCam.clearFlags = CameraClearFlags.SolidColor;
                roomCam.backgroundColor = Color.black;
                roomCam.nearClipPlane = 0.3f;
                roomCam.farClipPlane = 30f;
            }
            roomCam.transform.position = source.transform.position;
            roomCam.cullingMask = source.cullingMask & ~(1 << 5) & ~(1 << 26);   // the room's picture: no characters
            Shader.SetGlobalFloat("_BaldiReflectOn", 0f);
            roomCam.RenderToCubemap(room, 1 << face);
            Shader.SetGlobalFloat("_BaldiReflectOn", 1f);
            face = (face + 1) % 6;
            Shader.SetGlobalTexture("_BaldiRoomCube", room);
        }

        private void OnDestroy()
        {
            if (room != null) room.Release();
            if (picture != null) picture.Release();
        }
    }
}
