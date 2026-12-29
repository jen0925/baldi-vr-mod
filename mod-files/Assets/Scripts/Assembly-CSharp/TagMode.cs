using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Tag (a tester), multiplayer: holding interact and look back together for
// two seconds starts (or stops) a game of tag for everyone, with whoever
// started it as "it". Whoever is it is red on everyone's screen; getting right
// up to another player tags them, and they are it. Just after a tag the new
// "it" can't tag straight back for three seconds. Baldi still roams.
public static class TagMode
{
    private const float Reach = 5f;      // game units
    private const float NoTagBacks = 3f; // seconds
    private const float HoldToToggle = 2f;

    private static float held, lastTag = -99f;
    private static Text label;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GameObject runner = new GameObject("Tag Mode");
        Object.DontDestroyOnLoad(runner);
        runner.AddComponent<Runner>();
    }

    // Player ids travel as two halves (event positions are numbers to 2 decimals).
    private static Vector3 Pack(int id) => new Vector3((id >> 16) & 0xFFFF, id & 0xFFFF, 0f);
    private static int Unpack(Vector3 v) => (Mathf.RoundToInt(v.x) << 16) | Mathf.RoundToInt(v.y);

    // Called by SharedWorld for a tag event from another player.
    public static void Heard(string kind, Vector3 at)
    {
        if (kind == "TI") { Multiplayer.ItId = Unpack(at); lastTag = Time.unscaledTime; }
        else if (kind == "TX") Multiplayer.ItId = 0;
    }

    private static void Say(string words)
    {
        if (label == null)
        {
            if (string.IsNullOrEmpty(words)) return;
            GameObject holder = new GameObject("Tag Label", typeof(RectTransform));
            Object.DontDestroyOnLoad(holder);
            Canvas canvas = holder.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 91;
            CanvasScaler scaler = holder.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(480f, 360f);
            label = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            label.transform.SetParent(holder.transform, false);
            label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            label.fontSize = 18;
            label.alignment = TextAnchor.UpperCenter;
            label.rectTransform.anchorMin = new Vector2(0f, 1f);
            label.rectTransform.anchorMax = new Vector2(1f, 1f);
            label.rectTransform.anchoredPosition = new Vector2(0f, -40f);
            label.rectTransform.sizeDelta = new Vector2(0f, 50f);
        }
        label.text = words;
    }

    private class Runner : MonoBehaviour
    {
        private void Update()
        {
            bool inGame = SceneManager.GetActiveScene().name == "Game" && Singleton<CoreGameManager>.Instance != null && Singleton<InputManager>.Instance != null;
            if (!inGame || Multiplayer.PlayersHereCount == 0)
            {
                if (!inGame) Multiplayer.ItId = 0;
                held = 0f;
                Say("");
                return;
            }
            PlayerManager player = Singleton<CoreGameManager>.Instance.GetPlayer(0);
            if (player == null) return;
            InputManager input = Singleton<InputManager>.Instance;

            // Hold interact + look back to start or stop tag.
            if (input.GetDigitalInput("Interact", onDown: false) && input.GetDigitalInput("LookBack", onDown: false))
            {
                held += Time.unscaledDeltaTime;
                if (held >= HoldToToggle)
                {
                    held = -999f;   // once per hold
                    if (Multiplayer.ItId == 0)
                    {
                        Multiplayer.ItId = Multiplayer.MyId;
                        lastTag = Time.unscaledTime;
                        Multiplayer.SendEvent("TI", Pack(Multiplayer.MyId));
                    }
                    else
                    {
                        Multiplayer.ItId = 0;
                        Multiplayer.SendEvent("TX", Vector3.zero);
                    }
                }
            }
            else held = 0f;

            // Tag mode on in Fun settings: the player with the lowest id starts it.
            if (FunSettings.Tag && Multiplayer.ItId == 0 && held >= 0f && Time.unscaledTime - lastTag > NoTagBacks)
            {
                bool lowest = true;
                foreach (int id in Multiplayer.PlayersNear(player.transform.position, 99999f))
                    if (id < Multiplayer.MyId) lowest = false;
                if (lowest)
                {
                    Multiplayer.ItId = Multiplayer.MyId;
                    lastTag = Time.unscaledTime;
                    Multiplayer.SendEvent("TI", Pack(Multiplayer.MyId));
                }
            }

            if (Multiplayer.ItId == 0) { Say(""); return; }
            bool meIt = Multiplayer.ItId == Multiplayer.MyId;
            if (meIt && !GhostMode.Active && Time.unscaledTime - lastTag > NoTagBacks)
            {
                var near = Multiplayer.PlayersNear(player.transform.position, Reach);
                if (near.Count > 0)
                {
                    Multiplayer.ItId = near[0];
                    lastTag = Time.unscaledTime;
                    Multiplayer.SendEvent("TI", Pack(near[0]));
                }
            }
            meIt = Multiplayer.ItId == Multiplayer.MyId;
            bool fresh = Time.unscaledTime - lastTag < NoTagBacks;
            Say(meIt ? (fresh ? "TAG - YOU'RE IT!  (wait...)" : "TAG - YOU'RE IT! Catch someone!")
                     : "TAG - Player " + Multiplayer.SlotOfPlayer(Multiplayer.ItId) + " is it. RUN!");
            if (label != null) label.color = meIt ? new Color(1f, 0.4f, 0.4f) : Color.white;
        }
    }
}
