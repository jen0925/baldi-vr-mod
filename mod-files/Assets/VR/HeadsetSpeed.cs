using UnityEngine;

// The app on the Quest: as many frames a second as the headset can really
// keep up (the Quest 2 goes up to 120), with the edges of the view drawn a
// little coarser so it keeps up. 12-26 (a tester: "it's really laggy"): it
// asked for 120 and never let go, even when the headset couldn't do it, and
// kept trying a sharper picture that was too much, over and over. Now it
// looks at how many frames come late, every 2 seconds:
// - too many: a less sharp picture, and it doesn't go back up to the one that
//   was too much; at the least sharp (the headset's usual), fewer frames a
//   second (120, 90, 80, 72);
// - none for a while: a step sharper, up to 1.5 times.
// What it ends up with is kept for the next school and the next time. The
// loading screen, which is simple, is drawn at 1.7 times (VRRig.ShowLoadWord).
public static class HeadsetSpeed
{
    public static bool Loading;

#if UNITY_ANDROID && !UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GameObject runner = new GameObject("Headset Speed");
        Object.DontDestroyOnLoad(runner);
        runner.AddComponent<Runner>();
    }

    private class Runner : MonoBehaviour
    {
        private const float HighGraphicsSharpness = 0.75f;   // 1.5x was "4K", so 0.75x is "1080p"
        private const float Usual = 1.0f, Sharpest = 1.5f, LoadingSharpness = 1.7f, Step = 0.1f;
        private const float Window = 2f;        // seconds of frames looked at together
        private const float TooMany = 0.10f;    // this share of them late: too much for the headset
        private const float Hardly = 0.02f;     // under this: room for a sharper picture

        private bool done;
        private float[] rates;                  // what the headset offers, highest first
        private int rate;                       // the one asked for
        private float frame = 1f / 72f;         // seconds a frame may take
        private float scale = 1f;               // sharpness now
        private float held = Usual;             // the sharpness that goes well
        private float ceiling = Sharpest;       // no sharper than this: it was too much
        private int frames, late, badInARow, goodInARow, asked;
        private float windowEnd;

        // Kept per version, so a faster version gets a fresh try.
        private static string Key(string what) => "BaldiVR.Speed." + what + "." + Application.version;

        private bool school;                    // only the school counts: the menus are easy to draw

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += Changed;
            school = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Game";
        }

        // The first seconds of a school are always busy, so they don't count.
        private void Changed(UnityEngine.SceneManagement.Scene before, UnityEngine.SceneManagement.Scene scene)
        {
            school = scene.name == "Game";
            Skip(5f);
            if (done) PlayerPrefs.Save();
        }

        // Nor does the time under the Quest's own menu, or with the headset off.
        private void OnApplicationFocus(bool focus) => Skip(3f);
        private void OnApplicationPause(bool pause)
        {
            Skip(3f);
            if (pause && done) PlayerPrefs.Save();
        }

        private void Skip(float seconds)
        {
            frames = late = 0;
            windowEnd = Time.unscaledTime + seconds + Window;
            startAt = Time.unscaledTime + seconds;
        }
        private float startAt;

        // The headset only answers once it has started, so this keeps asking.
        private void Update()
        {
            if (done || !Unity.XR.Oculus.Performance.TryGetAvailableDisplayRefreshRates(out rates) || rates.Length == 0) return;
            System.Array.Sort(rates); System.Array.Reverse(rates);
            Debug.Log("[Speed] refresh rates offered: " + string.Join(", ", rates));
            float kept = Mathf.Max(72f, PlayerPrefs.GetFloat(Key("Rate"), 1000f));
            ceiling = Mathf.Clamp(PlayerPrefs.GetFloat(Key("Ceiling"), Sharpest), Usual, Sharpest);
            held = Mathf.Clamp(PlayerPrefs.GetFloat(Key("Sharp"), Usual), Usual, ceiling);
            // One step faster than last time, in case that was a bad day (a low
            // battery, a download): too much again, and it is back in seconds.
            for (int i = rates.Length - 1; i >= 0; i--) if (rates[i] > kept + 1f) { kept = rates[i]; break; }
            rate = 0;
            while (rate < rates.Length - 1 && (rates[rate] > kept + 1f || !Ask(rates[rate]))) rate++;
            if (rate == rates.Length - 1) Ask(rates[rate]);
            frame = 1f / Mathf.Max(72f, rates[rate]);
            Unity.XR.Oculus.Utils.SetFoveationLevel(2);
            Unity.XR.Oculus.Utils.EnableDynamicFFR(true);
            // The headset's processors ready for a busy game.
            bool cpu = Unity.XR.Oculus.Performance.TrySetCPULevel(3), gpu = Unity.XR.Oculus.Performance.TrySetGPULevel(3);
            Debug.Log("[Speed] asked for " + rates[rate] + " Hz, sharpness " + held + ", processors " + cpu + " " + gpu);
            Apply(held);
            done = true;
            Skip(5f);
        }

        private bool Ask(float hertz)
        {
            asked = 0;
            return hertz >= 71f && Unity.XR.Oculus.Performance.TrySetDisplayRefreshRate(hertz);
        }

        private void LateUpdate()
        {
            if (!done) return;
            if (Loading)
            {
                if (scale != LoadingSharpness) Apply(LoadingSharpness);
                Skip(5f);
                return;
            }
            // High Graphics lighting (a tester, 11-27) is the heavy one: always
            // "1080p". Every other look: the sharpness that goes well.
            bool high = Mathf.RoundToInt(Shader.GetGlobalFloat("_BaldiLightMode")) == 19;
            if (high && scale != HighGraphicsSharpness) { Apply(HighGraphicsSharpness); Skip(1f); }
            else if (!high && (scale == HighGraphicsSharpness || scale == LoadingSharpness)) { Apply(held); Skip(1f); }

            float took = Time.unscaledDeltaTime;
            if (!school || !Application.isFocused || Time.unscaledTime < startAt) return;
            // A long stop (the headset taken off, the Quest's own menu) is not lag.
            if (took > 0.5f) { Skip(2f); return; }
            frames++;
            if (took > frame * 1.3f) late++;
            if (Time.unscaledTime < windowEnd) return;

            // What the headset is really running at: it can take a moment to
            // change, or not do 120 at all (it is a setting on the Quest).
            if (Unity.XR.Oculus.Performance.TryGetDisplayRefreshRate(out float now) && now > 30f)
            {
                frame = 1f / now;
                if (now < rates[rate] - 5f && ++asked <= 3)
                {
                    Unity.XR.Oculus.Performance.TrySetDisplayRefreshRate(rates[rate]);
                    Skip(1f);
                    return;
                }
                if (now < rates[rate] - 5f)
                {
                    // It won't: go on with the rate it has.
                    while (rate < rates.Length - 1 && rates[rate] > now + 1f) rate++;
                }
            }
            float share = frames > 0 ? (float)late / frames : 0f;
            if (share > TooMany) TooMuch(share, high);
            else if (share < Hardly) { badInARow = 0; Fine(high); }
            else { badInARow = 0; goodInARow = 0; }
            frames = late = 0;
            if (windowEnd <= Time.unscaledTime) windowEnd = Time.unscaledTime + Window;
        }

        private void TooMuch(float share, bool high)
        {
            goodInARow = 0;
            badInARow++;
            if (badInARow < 2) return;   // once can be anything: twice in a row counts
            if (!high && scale > Usual + 0.01f)
            {
                badInARow = 0;
                ceiling = Mathf.Max(Usual, scale - Step);
                held = Mathf.Max(Usual, scale - 2f * Step);
                Apply(held);
                Keep(share);
            }
            else if (badInARow >= 3 && rate < rates.Length - 1 && rates[rate + 1] >= 71f)
            {
                badInARow = 0;
                rate++;
                Ask(rates[rate]);
                frame = 1f / rates[rate];
                ceiling = Sharpest;   // more time for each frame now
                Keep(share);
            }
        }

        private void Fine(bool high)
        {
            goodInARow++;
            if (high || goodInARow < 4 || scale + Step > ceiling + 0.01f) return;
            goodInARow = 0;
            held = scale + Step;
            Apply(held);
            Keep(0f);
        }

        private void Keep(float share)
        {
            PlayerPrefs.SetFloat(Key("Rate"), rates[rate]);
            PlayerPrefs.SetFloat(Key("Sharp"), held);
            PlayerPrefs.SetFloat(Key("Ceiling"), ceiling);
            Debug.Log("[Speed] " + Mathf.RoundToInt(share * 100f) + "% late: now " + rates[rate] + " Hz, sharpness " + held);
            Skip(1f);
        }

        private void Apply(float sharpness)
        {
            scale = sharpness;
            UnityEngine.XR.XRSettings.eyeTextureResolutionScale = sharpness;
        }
    }
#endif
}
