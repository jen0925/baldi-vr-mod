using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

// A PS4 controller (or any Bluetooth gamepad) paired with the Quest (a
// tester). Chosen in the options' Controls page ("Controls: Controller"; it
// starts on the Meta Quest 2 controllers) and used only then, and only while
// one is connected. In that mode the VR hands and the hand pad go and the
// item bar and staminometer are shown in the view (VRRig, HudManager).
// Only a joystick that is not a Quest controller is read. Every press and
// stick push is written to the log ("[Pad]") so the layout can be checked.
//   Left stick: walk          Right stick: turn (and the menu cursor)
//   Cross: interact / click   Circle (hold): look behind
//   Triangle: map             L1 / R1: item left / right
//   L2: run                   R2: use item (shoot the BSODA)
//   Options: pause            Both sticks clicked: VR / flat screen
public static class GamePad
{
    private static int pad;            // 1-based joystick number, 0 = none
    private static float nextLook;
    private static float nextLog;
    private static string lastNames = null;
    private static float nextNamesLog;

    // Android's gamepad layout, as Unity numbers it.
    private const int Cross = 0, Circle = 1, Square = 2, Triangle = 3, L1 = 4, R1 = 5, L2 = 6, R2 = 7, L3 = 8, R3 = 9, Options = 10;

    private const string Saved = "BaldiVR.UseController";

    // Chosen in the Controls page; off (the Quest controllers) to begin with.
    public static bool Chosen
    {
        get => PlayerPrefs.GetInt(Saved, 0) == 1;
        set { PlayerPrefs.SetInt(Saved, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    // Controller mode: on by itself whenever a controller is connected (a
    // tester: a Quest controller can be flat, so no menu is needed to turn it on).
    // Whichever was used last wins: a button on the PS4 controller switches to
    // controller mode, touching the Quest controllers switches back.
    public static bool UseController
    {
        get
        {
            if (!Connected) return false;
            if (Time.frameCount != checkedFrame)
            {
                checkedFrame = Time.frameCount;
                for (int b = 0; b <= 13; b++)
                    if (Button(b)) { padLast = true; break; }
                if (padLast && QuestUsed()) padLast = false;
            }
            return padLast;
        }
    }

    private static bool padLast;
    private static int checkedFrame = -1;
    private static readonly List<InputDevice> quest = new List<InputDevice>();

    private static bool QuestUsed()
    {
        InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.HeldInHand, quest);
        foreach (InputDevice d in quest)
        {
            if (d.TryGetFeatureValue(CommonUsages.triggerButton, out bool t) && t) return true;
            if (d.TryGetFeatureValue(CommonUsages.gripButton, out bool g) && g) return true;
            if (d.TryGetFeatureValue(CommonUsages.primaryButton, out bool a) && a) return true;
            if (d.TryGetFeatureValue(CommonUsages.secondaryButton, out bool b2) && b2) return true;
            if (d.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 st) && st.magnitude > 0.6f) return true;
        }
        return false;
    }

    public static bool BothSticks => UseController && Button(L3) && Button(R3);

    public static bool Connected
    {
        get
        {
            if (Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + 2f;
                Find();
            }
            return pad > 0;
        }
    }

    // The PS4 controller comes in as several joysticks (touchpad, motion,
    // sticks; the sticks one may have no name), so every joystick that is not
    // a Quest controller is read, and the strongest push wins.
    private static readonly List<int> pads = new List<int>();

    private static void Find()
    {
        string[] names = Input.GetJoystickNames();
        string all = string.Join(" | ", names);
        if (all != lastNames || Time.unscaledTime >= nextNamesLog)
        {
            lastNames = all;
            nextNamesLog = Time.unscaledTime + 10f;
            Debug.Log("[Pad] joysticks: " + (names.Length == 0 ? "none" : all));
        }
        pads.Clear();
        bool controller = false;
        for (int i = 0; i < names.Length && i < 8; i++)
        {
            string lower = (names[i] ?? "").ToLowerInvariant();
            if (lower.Length == 0 || lower.Contains("oculus") || lower.Contains("quest") || lower.Contains("meta")) continue;
            pads.Add(i + 1);
            if (lower.Contains("wireless controller") || lower.Contains("device") || lower.Contains("gamepad") || lower.Contains("controller")) controller = true;
        }
        pad = controller && pads.Count > 0 ? pads[0] : 0;
    }

    private static bool Button(int index)
    {
        foreach (int p in pads)
        {
            if (Input.GetKey((KeyCode)((int)KeyCode.Joystick1Button0 + (p - 1) * 20 + index))) return true;
        }
        return false;
    }

    private static float RawAxis(int axis)
    {
        float best = 0f;
        foreach (int p in pads)
        {
            float v = 0f;
            try { v = Input.GetAxisRaw("Joy" + p + "Axis" + axis); }
            catch (System.ArgumentException) { }
            if (Mathf.Abs(v) > Mathf.Abs(best)) best = v;
        }
        return best;
    }

    private static float Stick(int axis)
    {
        float value = RawAxis(axis);
        return Mathf.Abs(value) > 0.2f ? value : 0f;
    }

    private static bool Trigger(int button, int axis1, int axis2)
    {
        return Button(button) || RawAxis(axis1) > 0.5f || RawAxis(axis2) > 0.5f;
    }

    public static bool Pressed(string id)
    {
        if (!Connected) return false;
        LogPresses();   // logged even before it is chosen, to check the layout
        if (!UseController) return false;
        switch (id)
        {
            case "Interact":
            case "MouseSubmit":
            case "Click": return Button(Cross);
            case "LookBack": return Button(Circle);
            case "UseItem": return Trigger(R2, 14, 8);
            case "Map": return Button(Triangle);
            case "ItemLeft": return Button(L1);
            case "ItemRight": return Button(R1);
            case "Run": return Trigger(L2, 13, 7);
            case "Pause": return Button(Options);
            default: return false;
        }
    }

    // Left stick: axes 1 and 2 (down is positive on a gamepad, so flipped).
    // Right stick: axes 3 and 4.
    public static float Axis(string id)
    {
        if (!UseController) return 0f;
        switch (id)
        {
            case "MovementX": return Stick(1);
            case "MovementY": return -Stick(2);
            case "CameraX":
            case "CursorX": return Stick(3);
            case "CursorY": return -Stick(4);
            default: return 0f;
        }
    }

    private static void LogPresses()
    {
        if (Time.unscaledTime < nextLog) return;
        string pressed = "";
        foreach (int p in pads)
        {
            for (int b = 0; b < 20; b++)
                if (Input.GetKey((KeyCode)((int)KeyCode.Joystick1Button0 + (p - 1) * 20 + b))) pressed += " j" + p + "b" + b;
            for (int a = 1; a <= 20; a++)
            {
                float v = 0f;
                try { v = Input.GetAxisRaw("Joy" + p + "Axis" + a); } catch (System.ArgumentException) { }
                if (Mathf.Abs(v) > 0.5f) pressed += " j" + p + "a" + a + "=" + v.ToString("0.0");
            }
        }
        if (pressed.Length == 0) return;
        nextLog = Time.unscaledTime + 0.5f;
        Debug.Log("[Pad]" + pressed);
    }
}
