using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

// Multiplayer over the home Wi-Fi (a tester): up to 6 players, the Quest and
// this Mac's copy of the game. Everyone in the same school sees the others as
// a plain little figure (PlainKid), each in their own colour: the first to
// open the game is player 1 (green), then pink, blue, yellow, orange, purple.
// You never see yourself. Each copy sends where its player is a few times a
// second, to the whole network and straight to everyone it has heard from.
// This first part only shows each other; each player still has their own
// Baldi, notebooks and doors.
public static class Multiplayer
{
    private const int Port = 47777;
    private const int MaxPlayers = 6;
    private const float SendEvery = 1f / 15f;
    private const float Forget = 3f;   // seconds without word before a player is gone
    // green, pink, blue, yellow, orange, purple
    private static readonly Color32[] Shirts =
    {
        new Color32(70, 190, 80, 255), new Color32(245, 130, 185, 255), new Color32(70, 130, 235, 255),
        new Color32(245, 215, 60, 255), new Color32(245, 145, 45, 255), new Color32(150, 85, 215, 255),
    };

    private class Peer
    {
        public int id;
        public long joined;
        public string scene;
        public bool inSchool;
        public Vector3 at, target;
        public float floor;
        public float lastHeard;
        public IPEndPoint address;
        public SpriteRenderer body;
        public int shownSlot = -1;
        public bool ghost;
        public Vector3 lastAt;
        public float speed, step;
    }

    private static readonly int myId = new System.Random().Next(1, int.MaxValue);
    private static readonly long myJoin = DateTime.UtcNow.Ticks;
    private static readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
    private static readonly Queue<(string text, IPEndPoint from)> inbox = new Queue<(string, IPEndPoint)>();
    private static UdpClient socket;
    private static AndroidJavaObject multicastLock;
    private static readonly Sprite[] kids = new Sprite[MaxPlayers];

    public static int MySlot { get; private set; } = 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GameObject runner = new GameObject("Multiplayer");
        UnityEngine.Object.DontDestroyOnLoad(runner);
        runner.AddComponent<Runner>();
    }

    private const string OnKey = "BaldiVR.Multiplayer";

    // Off until it is ticked on the options' Comfort page: while it is on,
    // others on the same Wi-Fi can see that someone is playing, and join in.
    public static bool On
    {
        get => PlayerPrefs.GetInt(OnKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(OnKey, value ? 1 : 0);
            PlayerPrefs.Save();
            if (value && socket == null) Open();
            else if (!value) Close();
        }
    }

    private static void Close()
    {
        UdpClient old = socket;
        socket = null;
        try { old?.Close(); } catch (Exception) { }
        try { multicastLock?.Call("release"); } catch (Exception) { }
        multicastLock = null;
        lock (inbox) inbox.Clear();
        events.Clear();
        foreach (Peer peer in peers.Values) if (peer.body != null) UnityEngine.Object.Destroy(peer.body.gameObject);
        peers.Clear();
        foreach (var (body, since) in fading) if (body != null) UnityEngine.Object.Destroy(body.gameObject);
        fading.Clear();
        ItId = 0;
        MySlot = 1;
    }

    private static void Open()
    {
        // The game keeps running, and talking, with its window behind others.
        Application.runInBackground = true;
        try
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            // The Quest drops Wi-Fi broadcasts unless asked to keep them.
            try
            {
                using (AndroidJavaObject activity = new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaObject wifi = activity.Call<AndroidJavaObject>("getSystemService", "wifi"))
                {
                    multicastLock = wifi.Call<AndroidJavaObject>("createMulticastLock", "BaldiVR");
                    multicastLock.Call("setReferenceCounted", false);
                    multicastLock.Call("acquire");
                }
            }
            catch (Exception e) { Debug.Log("[Multiplayer] no broadcast lock: " + e.Message); }
#endif
            socket = new UdpClient();
            socket.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.Client.Bind(new IPEndPoint(IPAddress.Any, Port));
            socket.EnableBroadcast = true;
            socket.BeginReceive(Received, socket);
            Debug.Log("[Multiplayer] listening on " + Port + " as " + myId);
        }
        catch (Exception e)
        {
            Debug.Log("[Multiplayer] could not open: " + e.Message);
            socket = null;
        }
    }

    private static void Received(IAsyncResult result)
    {
        UdpClient mine = (UdpClient)result.AsyncState;
        try
        {
            IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
            byte[] data = mine.EndReceive(result, ref from);
            lock (inbox) { if (inbox.Count < 200) inbox.Enqueue((Encoding.ASCII.GetString(data), from)); }
        }
        catch (Exception) { }
        if (mine != socket) return;   // multiplayer was turned off
        try { mine.BeginReceive(Received, mine); } catch (Exception) { }
    }

    private static void Send(string text)
    {
        if (socket == null) return;
        byte[] data = Encoding.ASCII.GetBytes(text);
        try { socket.Send(data, data.Length, new IPEndPoint(IPAddress.Broadcast, Port)); } catch (Exception) { }
        foreach (Peer peer in peers.Values)
        {
            if (peer.address == null) continue;
            try { socket.Send(data, data.Length, peer.address); } catch (Exception) { }
        }
    }

    // Tag mode (Assembly-CSharp/TagMode.cs): the player who is "it" (0: no
    // game of tag), drawn red on everyone's screen.
    public static int ItId;

    // Player numbers (1 = first to join), for "player 2 is it".
    public static int SlotOfPlayer(int id)
    {
        var everyone = new List<(long, int)> { (myJoin, myId) };
        foreach (Peer peer in peers.Values) everyone.Add((peer.joined, peer.id));
        long joined = id == myId ? myJoin : (peers.TryGetValue(id, out Peer p) ? p.joined : long.MaxValue);
        return SlotOf(joined, id, everyone);
    }

    // The other players in this school close enough to tag (game units).
    public static List<int> PlayersNear(Vector3 at, float reach)
    {
        var near = new List<int>();
        string scene = SceneManager.GetActiveScene().name;
        foreach (Peer peer in peers.Values)
        {
            if (!peer.inSchool || peer.scene != scene || peer.ghost) continue;
            Vector3 d = peer.target - at; d.y = 0f;
            if (d.magnitude < reach) near.Add(peer.id);
        }
        return near;
    }

    // Ghost mode (Assembly-CSharp/GhostMode.cs): caught by Baldi in
    // multiplayer, the player carries on as a ghost the others see faded.
    public static bool IsGhost;

    // Other players in this same school who are still playing (not ghosts).
    public static int PlayersInSchool
    {
        get
        {
            int count = 0;
            string scene = SceneManager.GetActiveScene().name;
            foreach (Peer peer in peers.Values) if (peer.inSchool && peer.scene == scene && !peer.ghost) count++;
            return count;
        }
    }

    // Where the n-th other player in this school is (their eyes), for spectating.
    public static bool PlayerEyes(int n, out Vector3 at)
    {
        at = Vector3.zero;
        string scene = SceneManager.GetActiveScene().name;
        foreach (Peer peer in peers.Values)
        {
            if (!peer.inSchool || peer.scene != scene) continue;
            if (n-- == 0) { at = peer.target; return true; }
        }
        return false;
    }

    public static int PlayersHereCount
    {
        get
        {
            int count = 0;
            string scene = SceneManager.GetActiveScene().name;
            foreach (Peer peer in peers.Values) if (peer.inSchool && peer.scene == scene) count++;
            return count;
        }
    }

    public static int MyId => myId;
    public static bool HasPlayers => peers.Count > 0;
    private static readonly HashSet<int> knownIds = new HashSet<int>();
    public static bool IsPlayer(int id) { lock (knownIds) return knownIds.Contains(id); }

    public static void SendToPlayers(byte[] data)
    {
        if (socket == null) return;
        foreach (Peer peer in peers.Values)
        {
            if (peer.address == null) continue;
            try { socket.Send(data, data.Length, peer.address); } catch (Exception) { }
        }
    }

    // A player's kid in the school, if shown, and how tall it is.
    public static Transform BodyOf(int id, out float height)
    {
        height = 0f;
        if (!peers.TryGetValue(id, out Peer peer) || peer.body == null || !peer.body.gameObject.activeInHierarchy) return null;
        height = Mathf.Max(peer.target.y - peer.floor, 1f) * 1.12f;
        return peer.body.transform;
    }

    // The player's eyes in the school: the game's own camera there.
    private static Camera SchoolCamera()
    {
        foreach (Camera camera in Camera.allCameras)
        {
            if (camera.name == "MainCamera" && camera.isActiveAndEnabled) return camera;
        }
        return null;
    }

    private static float FloorUnder(Vector3 point)
    {
        return Physics.Raycast(point + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, 50f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? hit.point.y : point.y - 5f;
    }

    // ---- shared events: notebooks and doors (a tester) ----
    // BVE1|id|seq|scene|kind|x|y|z, sent three times (Wi-Fi can drop one).
    private static int eventSeq;
    private static readonly HashSet<long> seenEvents = new HashSet<long>();
    private static readonly Queue<(string kind, Vector3 at)> events = new Queue<(string, Vector3)>();

    public static void SendEvent(string kind, Vector3 at)
    {
        if (socket == null || peers.Count == 0) return;
        eventSeq++;
        string text = "BVE1|" + myId + "|" + eventSeq + "|" + SceneManager.GetActiveScene().name + "|" + kind + "|" + Num(at.x) + "|" + Num(at.y) + "|" + Num(at.z);
        byte[] data = Encoding.ASCII.GetBytes(text);
        for (int i = 0; i < 3; i++) SendToPlayers(data);
    }

    // The next thing another player did in this school, if any.
    public static bool TakeEvent(out string kind, out Vector3 at)
    {
        kind = null; at = Vector3.zero;
        if (events.Count == 0) return false;
        (kind, at) = events.Dequeue();
        return true;
    }

    private static void ReadEvent(string[] part)
    {
        if (part.Length < 8 || !int.TryParse(part[1], out int id) || id == myId || !int.TryParse(part[2], out int seq)) return;
        if (!seenEvents.Add(((long)id << 32) | (uint)seq)) return;
        if (part[3] != SceneManager.GetActiveScene().name) return;
        if (events.Count < 100) events.Enqueue((part[4], new Vector3(Num(part[5]), Num(part[6]), Num(part[7]))));
    }

    private static void Read(string text, IPEndPoint from)
    {
        // BVR1|id|joined|scene|inSchool|x|y|z|floor
        string[] part = text.Split('|');
        if (part.Length > 0 && part[0] == "BVE1") { ReadEvent(part); return; }
        if (part.Length < 9 || part[0] != "BVR1") return;
        if (!int.TryParse(part[1], out int id) || id == myId) return;
        if (!peers.TryGetValue(id, out Peer peer))
        {
            peer = new Peer { id = id };
            peers[id] = peer;
            Debug.Log("[Multiplayer] player joined");
        }
        long.TryParse(part[2], out peer.joined);
        peer.scene = part[3];
        peer.inSchool = part[4] == "1";
        float x = Num(part[5]), y = Num(part[6]), z = Num(part[7]);
        Vector3 target = new Vector3(x, y, z);
        if (peer.body == null || (peer.target - target).sqrMagnitude > 400f) peer.at = target;
        peer.target = target;
        peer.floor = Num(part[8]);
        peer.ghost = part.Length > 9 && part[9] == "g";
        peer.lastHeard = Time.unscaledTime;
        peer.address = new IPEndPoint(from.Address, Port);
    }

    private static float Num(string s) => float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : 0f;
    private static string Num(float v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

    // Player numbers by who opened the game first; the same order on every copy.
    private static int SlotOf(long joined, int id, List<(long joined, int id)> everyone)
    {
        int slot = 1;
        foreach (var other in everyone)
        {
            if (other.joined < joined || (other.joined == joined && other.id < id)) slot++;
        }
        return Mathf.Min(slot, MaxPlayers);
    }

    // The kid's walk (a tester): 12 frames per colour, frame 0 standing.
    private const int WalkFrames = 12;
    private static readonly Sprite[,] walk = new Sprite[MaxPlayers, WalkFrames];

    // A plain little figure: a round head, a shirt in the player's colour, and
    // arms and legs that swing as they walk (frame 0 stands still).
    private static Texture2D PlainKid(int i, int frame)
    {
        const int w = 64, h = 150;
        Color32[] pixels = new Color32[w * h];
        Color32 skin = new Color32(240, 205, 170, 255), trousers = new Color32(55, 60, 85, 255), shoes = new Color32(30, 30, 35, 255), ink = new Color32(35, 30, 30, 255);
        float swing = frame == 0 ? 0f : Mathf.Sin(frame * Mathf.PI * 2f / WalkFrames) * 9f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f - w / 2f, py = y + 0.5f;
                Color32 c = new Color32(0, 0, 0, 0);
                for (int side = -1; side <= 1; side += 2)
                {
                    float leg = side * 8f + side * swing * (1f - py / 54f);
                    if (py > 2f && py < 54f && Mathf.Abs(px - leg) < 6f) c = py < 9f ? shoes : trousers;
                    float arm = side * 19f - side * swing * 0.6f * (1f - (py - 58f) / 44f);
                    if (py > 58f && py < 102f && Mathf.Abs(px - arm) < 4.5f) c = py < 66f ? skin : Shirts[i];
                }
                if (py > 50f && py < 105f && Mathf.Abs(px) < 16f) c = Shirts[i];
                float hx = px, hy = py - 125f;
                if (hx * hx + hy * hy < 22f * 22f)
                {
                    c = skin;
                    float ex = Mathf.Abs(hx) - 8f, ey = hy - 3f, d = Mathf.Sqrt(hx * hx + hy * hy);
                    if (ex * ex + ey * ey < 7f || (hy < -6f && d > 11f && d < 13.5f)) c = ink;
                }
                pixels[y * w + x] = c;
            }
        }
        Texture2D picture = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        picture.SetPixels32(pixels);
        picture.Apply();
        return picture;
    }

    private static Sprite Kid(int slot, int frame = 0)
    {
        int i = Mathf.Clamp(slot, 1, MaxPlayers) - 1;
        frame = ((frame % WalkFrames) + WalkFrames) % WalkFrames;
        if (walk[i, frame] == null)
        {
            Texture2D picture = PlainKid(i, frame);
            picture.filterMode = FilterMode.Point;
            walk[i, frame] = Sprite.Create(picture, new Rect(0, 0, picture.width, picture.height), new Vector2(0.5f, 0f), 100f);
        }
        return walk[i, frame];
    }

    // The look of the school's characters (Baldi's own sprite), so the other
    // players are lit like everyone else and face the viewer the same way.
    private static Material look;
    private static int lookLayer = -1;

    // 12-18: third person (O key) shows you as the same kid the other
    // players see in multiplayer.
    public static Sprite MyKid(int frame) => Kid(MySlot, frame);
    public static Material KidLook() { FindLook(); return look; }
    public static int KidLayer => lookLayer;

    private static void FindLook()
    {
        if (look != null) return;
        // The characters' own material, loaded with the school even before
        // Baldi appears (in Classic he only comes after the first notebook):
        // it gives them the school's light and the VR thickness Baldi has.
        foreach (Material material in Resources.FindObjectsOfTypeAll<Material>())
        {
            if (material != null && material.name == "SpriteStandard_Billboard")
            {
                look = material;
                lookLayer = 9;   // the characters' layer (Baldi's sprite)
                break;
            }
        }
        // Better still, a character's own sprite, for the exact layer.
        foreach (SpriteRenderer sprite in UnityEngine.Object.FindObjectsOfType<SpriteRenderer>())
        {
            if (sprite.sharedMaterial == null || !sprite.sharedMaterial.name.StartsWith("SpriteStandard_Billboard")) continue;
            if (sprite.transform.parent == null || sprite.gameObject.name.StartsWith("Player ")) continue;
            if (look == null) look = sprite.sharedMaterial;
            lookLayer = sprite.gameObject.layer;
            return;
        }
    }

    private const float FadeTime = 2f;
    private static Material fadeMaterial;
    private static readonly List<(SpriteRenderer body, float since)> fading = new List<(SpriteRenderer, float)>();

    private class Runner : MonoBehaviour
    {
        private float nextSend;
        private readonly List<(long joined, int id)> everyone = new List<(long joined, int id)>();

        private void Start() { if (On) Open(); }

        private void OnApplicationQuit()
        {
            try { socket?.Close(); } catch (Exception) { }
            try { multicastLock?.Call("release"); } catch (Exception) { }
        }

        private void Update()
        {
            if (socket == null) return;
            lock (inbox)
            {
                while (inbox.Count > 0)
                {
                    var (text, from) = inbox.Dequeue();
                    Read(text, from);
                }
            }

            List<int> gone = null;
            foreach (Peer peer in peers.Values)
            {
                if (Time.unscaledTime - peer.lastHeard <= Forget) continue;
                if (gone == null) gone = new List<int>();
                gone.Add(peer.id);
            }
            if (gone != null)
            {
                foreach (int id in gone)
                {
                    SpriteRenderer body = peers[id].body;
                    if (body != null)
                    {
                        // Fades out where they stood (a tester), rather than vanishing.
                        if (body.gameObject.activeSelf && fadeMaterial != null)
                        {
                            body.sharedMaterial = fadeMaterial;
                            fading.Add((body, Time.unscaledTime));
                        }
                        else Destroy(body.gameObject);
                    }
                    peers.Remove(id);
                    Debug.Log("[Multiplayer] player left");
                }
            }
            for (int i = fading.Count - 1; i >= 0; i--)
            {
                var (body, since) = fading[i];
                float left = 1f - (Time.unscaledTime - since) / FadeTime;
                if (body == null || left <= 0f)
                {
                    if (body != null) Destroy(body.gameObject);
                    fading.RemoveAt(i);
                    continue;
                }
                body.color = new Color(0.85f, 0.85f, 0.85f, left);
            }

            lock (knownIds)
            {
                knownIds.Clear();
                foreach (int id in peers.Keys) knownIds.Add(id);
            }

            everyone.Clear();
            everyone.Add((myJoin, myId));
            foreach (Peer peer in peers.Values) everyone.Add((peer.joined, peer.id));
            MySlot = SlotOf(myJoin, myId, everyone);

            string scene = SceneManager.GetActiveScene().name;
            Camera eyes = SchoolCamera();
            bool inSchool = eyes != null && VRRig_InSchool(eyes);
            if (Time.unscaledTime >= nextSend)
            {
                // Alone, it only says hello now and then (12-26, lag); as soon as
                // someone else is heard it goes back to 15 times a second.
                nextSend = Time.unscaledTime + (peers.Count == 0 ? 0.5f : SendEvery);
                Vector3 at = eyes != null ? eyes.transform.position : Vector3.zero;
                float floor = eyes != null ? FloorUnder(at) : 0f;
                Send("BVR1|" + myId + "|" + myJoin + "|" + scene + "|" + (inSchool ? "1" : "0") + "|" + Num(at.x) + "|" + Num(at.y) + "|" + Num(at.z) + "|" + Num(floor) + (IsGhost ? "|g" : "|"));
            }

            if (inSchool) FindLook(); else look = null;
            foreach (Peer peer in peers.Values)
            {
                bool show = inSchool && peer.inSchool && peer.scene == scene;
                if (!show)
                {
                    if (peer.body != null) peer.body.gameObject.SetActive(false);
                    continue;
                }
                int slot = SlotOf(peer.joined, peer.id, everyone);
                if (peer.body == null)
                {
                    // Made only once the characters' material is found, so the
                    // kid is built the way Baldi is from the first frame (and the
                    // shadows see him as a character).
                    if (look == null) continue;
                    GameObject kid = new GameObject("Player " + slot);
                    kid.layer = lookLayer;
                    peer.body = kid.AddComponent<SpriteRenderer>();
                    // The plain see-through sprite look, kept for fading out.
                    if (fadeMaterial == null) fadeMaterial = peer.body.sharedMaterial;
                    peer.body.sprite = Kid(slot);
                    peer.body.sharedMaterial = look;
                    peer.lastAt = peer.at;
                    peer.at = peer.target;
                }
                if (peer.shownSlot != slot)
                {
                    peer.body.gameObject.name = "Player " + slot;
                    peer.shownSlot = slot;
                }
                // Walking: steps as fast as they move; standing still, frame 0.
                Vector3 moved = peer.at - peer.lastAt;
                moved.y = 0f;
                peer.lastAt = peer.at;
                float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
                peer.speed = Mathf.Lerp(peer.speed, moved.magnitude / dt, 1f - Mathf.Exp(-10f * dt));
                if (peer.speed > 1f) peer.step += peer.speed * dt * 0.8f;
                else peer.step = 0f;
                peer.body.sprite = Kid(slot, Mathf.FloorToInt(peer.step));
                // A ghost (caught by Baldi) is drawn see-through and pale.
                Material want = peer.ghost && fadeMaterial != null ? fadeMaterial : look;
                if (want != null && peer.body.sharedMaterial != want)
                {
                    peer.body.sharedMaterial = want;
                    peer.body.gameObject.layer = lookLayer;
                }
                peer.body.color = peer.ghost ? new Color(0.75f, 0.9f, 1f, 0.45f) : (peer.id == ItId ? new Color(1f, 0.35f, 0.35f) : Color.white);
                peer.body.gameObject.SetActive(true);
                // Smoothly between the few updates a second.
                peer.at = Vector3.Lerp(peer.at, peer.target, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
                float eyeHeight = Mathf.Max(peer.target.y - peer.floor, 1f);
                float height = eyeHeight * 1.12f;
                Transform body = peer.body.transform;
                body.position = new Vector3(peer.at.x, peer.floor, peer.at.z);
                Sprite sprite = peer.body.sprite;
                float spriteHeight = sprite != null ? sprite.bounds.size.y : 1f;
                body.localScale = Vector3.one * (height / spriteHeight);
                Vector3 toViewer = eyes.transform.position - body.position;
                toViewer.y = 0f;
                if (toViewer.sqrMagnitude > 0.0001f) body.rotation = Quaternion.LookRotation(-toViewer.normalized, Vector3.up);
            }
        }

        // In the school (not a menu): the game's camera is there and following a player.
        private static bool VRRig_InSchool(Camera eyes) => eyes.gameObject.scene.IsValid() && SceneManager.GetActiveScene().name != "MainMenu";
    }
}
