using UnityEngine;

// 12-18 (a tester): press O to switch between first person and third
// person. In third person the camera sits behind and above you. Press O again to
// go back. Off in the VR headset (only on the Mac). You show as the same
// kid the other player sees in multiplayer, walking as you move.
[DefaultExecutionOrder(10000)]
public class ThirdPerson : MonoBehaviour
{
    public static bool On;
    private GameObject body;
    private SpriteRenderer kid;
    private GameCamera rig;
    private Vector3 lastFeet;
    private float speed, step;
    private const float Back = 9f, Up = 1.8f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GameObject go = new GameObject("Third Person (O)");
        DontDestroyOnLoad(go);
        go.AddComponent<ThirdPerson>();
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-third") >= 0) On = true;   // test switch
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.O))
        {
            On = !On;
            Debug.Log("[ThirdPerson] " + (On ? "on" : "off") + " rig " + (FindObjectOfType<GameCamera>() != null));
        }
    }

    private void LateUpdate()
    {
        PlayerManager me = Singleton<CoreGameManager>.Instance != null ? Singleton<CoreGameManager>.Instance.GetPlayer(0) : null;
        bool use = On && me != null && !VRRig.InVR;
        if (body != null) body.SetActive(use);
        if (!use) return;
        // the game's own camera rig (GameCamera); Camera.main is not set in
        // the school, which is why the first try did nothing
        if (rig == null) rig = FindObjectOfType<GameCamera>();
        if (rig == null) return;
        Transform cam = rig.transform;
        if (body == null)
        {
            // the same kid the other player sees you as in multiplayer
            body = new GameObject("You (third person)");
            kid = body.AddComponent<SpriteRenderer>();
        }
        Material lookMat = Multiplayer.KidLook();
        if (lookMat != null && kid.sharedMaterial != lookMat) { kid.sharedMaterial = lookMat; if (Multiplayer.KidLayer >= 0) body.layer = Multiplayer.KidLayer; }
        Vector3 feet = me.transform.position;
        float floor = Physics.Raycast(feet + Vector3.up, Vector3.down, out RaycastHit ground, 20f, ~0, QueryTriggerInteraction.Ignore) ? ground.point.y : feet.y - 5f;
        // walking steps as fast as you move; standing still, frame 0
        Vector3 moved = feet - lastFeet; moved.y = 0f; lastFeet = feet;
        float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
        speed = Mathf.Lerp(speed, moved.magnitude / dt, 1f - Mathf.Exp(-10f * dt));
        if (speed > 1f) step += speed * dt * 0.8f; else step = 0f;
        kid.sprite = Multiplayer.MyKid(Mathf.FloorToInt(step));
        float height = Mathf.Max(cam.position.y - floor, 1f) * 1.12f;
        float spriteHeight = kid.sprite != null ? kid.sprite.bounds.size.y : 1f;
        body.transform.localScale = Vector3.one * (height / spriteHeight);
        Vector3 look = cam.forward; look.y = 0f;
        if (look.sqrMagnitude < 0.001f) look = me.transform.forward;
        look.Normalize();
        body.transform.position = new Vector3(feet.x, floor, feet.z);
        // camera: behind and above, pulled in if a wall is in the way
        Vector3 eye = cam.position;
        Vector3 want = eye - look * Back + Vector3.up * Up;
        Vector3 dir = want - eye;
        if (Physics.SphereCast(eye, 0.4f, dir.normalized, out RaycastHit wall, dir.magnitude, ~0, QueryTriggerInteraction.Ignore))
            want = eye + dir.normalized * Mathf.Max(0.5f, wall.distance - 0.3f);
        cam.position = want;
        cam.rotation = Quaternion.LookRotation((eye + look * 6f) - want);
    }
}
