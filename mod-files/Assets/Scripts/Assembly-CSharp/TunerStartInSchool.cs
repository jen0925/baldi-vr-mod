using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Lighting Tuner's "Start In School" (a tester, 11-26), in Unity only: when
// Play is pressed, skip the launcher and the menus and start a Story game by
// itself (like the Mac test tool), so the lighting sliders can be tried at once.
public class TunerStartInSchool : MonoBehaviour
{
#if UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        LightingTune tune = Resources.Load<LightingTune>("VR/LightingTune");
        if (tune == null || !tune.startInSchool) return;
        DontDestroyOnLoad(new GameObject("Tuner Start In School").AddComponent<TunerStartInSchool>().gameObject);
    }

    private IEnumerator Start()
    {
        while (true)
        {
            string scene = SceneManager.GetActiveScene().name;
            if (scene == "ClassicLauncher") { SceneManager.LoadScene("Logo"); yield return new WaitForSecondsRealtime(1f); continue; }
            if (scene == "MainMenu") break;
            WarningScreen warning = FindObjectOfType<WarningScreen>();
            if (warning != null && !string.IsNullOrEmpty(warning.scene)) { SceneManager.LoadScene(warning.scene); yield return new WaitForSecondsRealtime(1f); continue; }
            yield return new WaitForSecondsRealtime(0.5f);
        }
        yield return new WaitForSecondsRealtime(2f);
        foreach (GameLoader gl in Resources.FindObjectsOfTypeAll<GameLoader>())
        {
            if (!gl.gameObject.scene.IsValid()) continue;
            gl.SetStyle(0);
            gl.StartGame(0);
            Debug.Log("[Tuner] started a game in the school");
            break;
        }
        Destroy(gameObject);
    }
#endif
}
