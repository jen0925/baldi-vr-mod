using System.Collections.Generic;
using UnityEngine;

// The options in the pause menu, in full VR (a tester): his own full
// clipboard picture (Resources/VR/ClipboardWhole, the same one as the mode
// menu's), as tall as the game's screen, with the plain white sheet behind it
// put away. Everything on the options screen (titles, buttons, text) is
// shrunk and moved together from the game's paper onto this clipboard's
// paper, so all of it is on the clipboard. The pause screen itself (the
// chalkboard) is left as the game made it. On in full VR and on the Mac.
public static class PauseClipboard
{
    private const float ScreenHeight = 360f;   // the game's screen, in its units
    // The white paper in ClipboardWhole (pixels from its top left).
    private const float PaperLeft = 25f, PaperRight = 173f, PaperTop = 24f, PaperBottom = 255f;
    // The white paper in the game's own options clipboard (480 x 360).
    private const float OldLeft = 62f, OldRight = 425f, OldTop = 54f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GameObject runner = new GameObject("VR Pause Clipboard");
        Object.DontDestroyOnLoad(runner);
        runner.AddComponent<Runner>();
    }

    private class Runner : MonoBehaviour
    {
        // Every Options screen in the pause menus (11-27: there can be more
        // than one copy; before, only the first one found got the clipboard,
        // which was not always the one on screen).
        private readonly List<Board> boards = new List<Board>();
        private float nextLook;

        private void Update()
        {
            MenuClipboard.UpdateOffVR();
            boards.RemoveAll(b => b.board == null);
            // Look only while none is known (a search of everything is slow; once a
            // second all game long made the school lag - 11-27).
            if (boards.Count == 0 && Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + 1f;
                Find();
            }
            // Full VR, and the Mac too (a tester, 11-25): the full clipboard everywhere.
            bool vr = VRRig.InFullVR || !VRRig.InVR;
            foreach (Board b in boards) b.Update(vr);
        }

        private void Find()
        {
            foreach (Transform part in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (part.name != "Base" || !part.gameObject.scene.IsValid()) continue;
                Transform parent = part.parent;
                if (parent == null || parent.name != "Options" || parent.parent == null || parent.parent.name != "PauseMenuScreens") continue;
                Transform bg = part.Find("BG");
                UnityEngine.UI.Image image = bg != null ? bg.GetComponent<UnityEngine.UI.Image>() : null;
                if (image == null || boards.Exists(b => b.board == image)) continue;
                Transform white = part.Find("White");
                boards.Add(new Board
                {
                    options = parent,
                    board = image,
                    sheet = white != null ? white.GetComponent<UnityEngine.UI.Image>() : null,
                });
            }
        }
    }

    private static Sprite whole;
    private static bool none;   // no clipboard picture: the game's own stays

    private class Board
    {
        public Transform options;
        public UnityEngine.UI.Image board, sheet;
        private Sprite original;
        private Vector2 boardSize, boardAt;
        private readonly List<(RectTransform part, Vector3 scale, Vector2 at)> shrunk = new List<(RectTransform, Vector3, Vector2)>();

        public void Update(bool vr)
        {
            if (none) return;
            if (sheet != null) sheet.enabled = !vr;
            // The game can put its own picture back; if so, do it again.
            if (original != null && board.sprite != whole) { original = null; Restore(); }
            if (vr && original == null && board.sprite != null) Apply();
            else if (!vr && original != null) Restore();
        }

        private void Apply()
        {
            if (whole == null)
            {
                Texture2D picture = Resources.Load<Texture2D>("VR/ClipboardWhole");
                if (picture == null) { none = true; if (sheet != null) sheet.enabled = true; Debug.Log("[PauseClipboard] no ClipboardWhole picture"); return; }
                picture.filterMode = FilterMode.Point;
                whole = Sprite.Create(picture, new Rect(0, 0, picture.width, picture.height), new Vector2(0.5f, 0.5f));
            }
            original = board.sprite;
            RectTransform rect = board.rectTransform;
            boardSize = rect.sizeDelta;
            boardAt = rect.anchoredPosition;
            float pw = whole.rect.width, ph = whole.rect.height;
            float s = ScreenHeight / ph;   // screen units per picture pixel
            board.sprite = whole;
            rect.sizeDelta = new Vector2(pw * s, ScreenHeight);
            rect.anchoredPosition = Vector2.zero;
            // Its paper, in screen units from the middle (y up).
            float left = -pw * s * 0.5f + PaperLeft * s, right = -pw * s * 0.5f + (PaperRight + 1f) * s;
            float top = ScreenHeight * 0.5f - PaperTop * s, bottom = ScreenHeight * 0.5f - (PaperBottom + 1f) * s;
            // The game's paper, the same way (it runs off the screen's bottom).
            float oldLeft = OldLeft - 240f, oldRight = OldRight + 1f - 240f, oldTop = 180f - OldTop, oldBottom = -180f;
            float k = Mathf.Min((right - left) / (oldRight - oldLeft), (top - bottom) / (oldTop - oldBottom));
            Vector2 shift = new Vector2((left + right) * 0.5f - k * (oldLeft + oldRight) * 0.5f, top - k * oldTop);
            shrunk.Clear();
            foreach (Transform child in options)
            {
                RectTransform part = child as RectTransform;
                if (part == null || part == board.transform.parent) continue;   // the clipboard itself stays full size
                shrunk.Add((part, part.localScale, part.anchoredPosition));
                part.localScale = part.localScale * k;
                part.anchoredPosition = part.anchoredPosition * k + shift;
            }
            Debug.Log("[PauseClipboard] full clipboard on " + options.GetInstanceID() + ", " + shrunk.Count + " parts moved onto it");
        }

        private void Restore()
        {
            if (original != null)
            {
                board.sprite = original;
                board.rectTransform.sizeDelta = boardSize;
                board.rectTransform.anchoredPosition = boardAt;
            }
            foreach (var (part, scale, at) in shrunk)
            {
                if (part == null) continue;
                part.localScale = scale;
                part.anchoredPosition = at;
            }
            shrunk.Clear();
            original = null;
        }
    }
}
