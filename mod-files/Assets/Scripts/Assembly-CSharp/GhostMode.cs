using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Ghost mode (a tester), multiplayer only: caught by Baldi while another
// player is still in the school, the player is not out - they become a ghost
// instead: Baldi can no longer catch them, they float through walls, can't
// pick up notebooks, and the others see them faded (Multiplayer.IsGhost).
// Interact (A / Cross / click) switches between moving freely and spectating
// each other player in turn. Once nobody else is left playing, the game ends
// back at the menu.
public static class GhostMode
{
    public static bool Active { get; private set; }

    // Off: getting caught ends your game like normal (no ghost, no ghost text).
    public const bool Enabled = false;

    private const int NoClipLayer = 12, NormalLayer = 16;   // as the debug menu's no-clip
    private static int watching = -1;                        // -1: free, else the n-th player
    private static float aloneFor;
    private static Text label;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GameObject runner = new GameObject("Ghost Mode");
        Object.DontDestroyOnLoad(runner);
        runner.AddComponent<Runner>();
    }

    // Caught while others still play: asks "spectate?" first. True means the
    // game goes on for now (asking, or a ghost).
    private static Baldi askedBy;
    private static PlayerManager asked;
    public static bool Asking => askedBy != null;

    public static bool AskToSpectate(PlayerManager player, Baldi baldi)
    {
        if (!Enabled) return false;
        if (Active) return true;
        if (Multiplayer.PlayersInSchool == 0) return false;
        askedBy = baldi;
        asked = player;
        player.invincible = true;
        ShowLabel("Baldi caught you!\nDo you want to spectate the game?\nInteract = Yes     Look back = No");
        return true;
    }

    // Called by Baldi as he catches the player: true means the player became a
    // ghost and the game goes on.
    public static bool TryBecomeGhost(PlayerManager player)
    {
        if (!Enabled) return false;
        if (Active) return true;
        if (Multiplayer.PlayersInSchool == 0) return false;
        Active = true;
        Multiplayer.IsGhost = true;
        watching = -1;
        aloneFor = 0f;
        player.invincible = true;
        player.gameObject.layer = NoClipLayer;
        Debug.Log("[Ghost] caught: now a ghost");
        return true;
    }

    private static void End()
    {
        Active = false;
        Multiplayer.IsGhost = false;
        watching = -1;
        if (label != null) Object.Destroy(label.transform.root.gameObject);
        label = null;
    }

    private static void ShowLabel(string words)
    {
        if (label == null)
        {
            GameObject holder = new GameObject("Ghost Label", typeof(RectTransform));
            Object.DontDestroyOnLoad(holder);
            Canvas canvas = holder.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            CanvasScaler scaler = holder.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(480f, 360f);
            label = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            label.transform.SetParent(holder.transform, false);
            label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            label.fontSize = 16;
            label.alignment = TextAnchor.UpperCenter;
            label.color = new Color(0.8f, 0.95f, 1f);
            label.rectTransform.anchorMin = new Vector2(0f, 1f);
            label.rectTransform.anchorMax = new Vector2(1f, 1f);
            label.rectTransform.anchoredPosition = new Vector2(0f, -70f);
            label.rectTransform.sizeDelta = new Vector2(0f, 60f);
        }
        label.text = words;
    }

    private class Runner : MonoBehaviour
    {
        private void Update()
        {
            if (Asking)
            {
                InputManager input = Singleton<InputManager>.Instance;
                bool gone = SceneManager.GetActiveScene().name != "Game" || asked == null || input == null;
                if (gone) { askedBy = null; asked = null; End(); return; }
                if (input.GetDigitalInput("Interact", onDown: true))
                {
                    PlayerManager p = asked;
                    askedBy = null; asked = null;
                    TryBecomeGhost(p);
                }
                else if (input.GetDigitalInput("LookBack", onDown: true) || Multiplayer.PlayersInSchool == 0)
                {
                    Baldi b = askedBy; PlayerManager p = asked;
                    askedBy = null; asked = null;
                    End();
                    p.invincible = false;
                    b.FinishCatch(p.transform);
                }
                return;
            }
            if (!Active) return;
            if (SceneManager.GetActiveScene().name != "Game" || Singleton<CoreGameManager>.Instance == null)
            {
                End();
                return;
            }
            PlayerManager player = Singleton<CoreGameManager>.Instance.GetPlayer(0);
            if (player == null) return;
            player.invincible = true;
            if (player.gameObject.layer != NoClipLayer) player.gameObject.layer = NoClipLayer;

            int others = Multiplayer.PlayersHereCount;
            if (Singleton<InputManager>.Instance.GetDigitalInput("Interact", onDown: true))
            {
                watching++;
                if (watching >= others) watching = -1;
            }
            if (watching >= others) watching = -1;
            if (watching >= 0 && Multiplayer.PlayerEyes(watching, out Vector3 eyes))
            {
                // Following them: just behind where they stand.
                Vector3 at = eyes;
                at.y = player.transform.position.y;
                player.transform.position = at;
                ShowLabel("GHOST - watching player " + (watching + 1) + "\nPress interact for the next player");
            }
            else
            {
                ShowLabel("GHOST - Baldi caught you\nPress interact to watch the other players");
            }

            // Nobody left playing: the game is over.
            aloneFor = Multiplayer.PlayersInSchool == 0 ? aloneFor + Time.unscaledDeltaTime : 0f;
            if (aloneFor > 5f)
            {
                End();
                player.invincible = false;
                player.gameObject.layer = NormalLayer;
                Singleton<CoreGameManager>.Instance.ReturnToMenu();
            }
        }
    }
}
