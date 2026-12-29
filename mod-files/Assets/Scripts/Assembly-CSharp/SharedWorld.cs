using UnityEngine;

// Multiplayer (a tester): what another player does in the school happens here
// too. Notebooks they collect are gone here and count; doors they open open
// here; exits they reach close here too (the last one each player escapes by
// themselves). The school is
// the same everywhere, so each thing is found by where it is.
public static class SharedWorld
{
    private const float Near = 4f;   // game units

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GameObject runner = new GameObject("Shared World");
        Object.DontDestroyOnLoad(runner);
        runner.AddComponent<Runner>();
    }

    private static T Nearest<T>(Vector3 at) where T : Component
    {
        T best = null;
        float bestDistance = Near;
        foreach (T thing in Object.FindObjectsOfType<T>())
        {
            Vector3 d = thing.transform.position - at;
            d.y = 0f;
            float distance = d.magnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = thing;
            }
        }
        return best;
    }

    private class Runner : MonoBehaviour
    {
        private void Update()
        {
            while (Multiplayer.TakeEvent(out string kind, out Vector3 at))
            {
                if (kind == "WD") continue;   // the camping trip is gone (12-18)
                if (kind == "TI" || kind == "TX")
                {
                    TagMode.Heard(kind, at);
                    continue;
                }
                if (kind == "FR") continue;   // the camping trip is gone (12-18)
                if (Singleton<BaseGameManager>.Instance == null) continue;
                switch (kind)
                {
                    case "EX":
                        Elevator exit = Nearest<Elevator>(at);
                        if (exit != null) Singleton<BaseGameManager>.Instance.CloseElevatorFromOtherPlayer(exit);
                        break;
                    case "NB":
                        Notebook notebook = Nearest<Notebook>(at);
                        if (notebook != null) notebook.CollectFromOtherPlayer();
                        break;
                    case "SD":
                        StandardDoor door = Nearest<StandardDoor>(at);
                        if (door != null) door.OpenFromOtherPlayer();
                        break;
                    case "BM":
                        // Another player got a math problem wrong: Baldi is
                        // mad here too (and comes out if he wasn't yet).
                        ClassicBaseManager cbm = Singleton<BaseGameManager>.Instance as ClassicBaseManager;
                        if (cbm != null && !cbm.spoopMode && !cbm.gameFinished)
                        {
                            Singleton<MusicManager>.Instance.StopMidi();
                            cbm.ActivateSpoopMode();
                        }
                        Baldi mad = Singleton<BaseGameManager>.Instance.Ec.GetBaldi();
                        if (mad != null)
                        {
                            if (at.x > 0.5f) mad.GetExtraAnger(1f);
                            else mad.GetAngry(1f);
                        }
                        break;
                    case "BA":
                        Singleton<BaseGameManager>.Instance.AngerBaldi(at.x);
                        break;
                    case "SW":
                        SwingDoor swing = Nearest<SwingDoor>(at);
                        if (swing != null) swing.OpenFromOtherPlayer();
                        break;
                }
            }
        }
    }
}
