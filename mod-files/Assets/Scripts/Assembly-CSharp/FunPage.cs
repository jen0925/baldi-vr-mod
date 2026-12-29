using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Fun settings (a tester): tag mode on or off.
public static class FunSettings
{
	public static bool Tag
	{
		get => FunClipboard.Enabled && PlayerPrefs.GetInt("FunTag", 0) == 1;   // off while Tag Mode is taken off
		set { PlayerPrefs.SetInt("FunTag", value ? 1 : 0); PlayerPrefs.Save(); }
	}
}

// Adds "Tag mode" to the Play screen's Fun Settings clipboard and packs the
// rows closer and smaller so all five fit on it.
public static class FunClipboard
{
	private const float Step = 24f, Scale = 0.75f, Top = -26f;
	public const bool Enabled = false;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		// Tag Mode taken off (a tester): the Fun Settings clipboard stays as it
		// was before, with no extra row and the rows where the game put them.
		if (!Enabled) return;
		GameObject runner = new GameObject("Fun Clipboard");
		Object.DontDestroyOnLoad(runner);
		runner.AddComponent<Runner>();
	}

	private class Runner : MonoBehaviour
	{
		private Transform done;
		private GameObject check;

		private void Update()
		{
			if (check != null) check.SetActive(FunSettings.Tag);
			if (done != null || SceneManager.GetActiveScene().name != "MainMenu") return;
			foreach (FunSetting setting in Resources.FindObjectsOfTypeAll<FunSetting>())
			{
				Transform list = setting.transform.parent;
				if (setting.gameObject.scene.name != "MainMenu" || list == null || list.name != "FunSettings") continue;
				Patch(list);
				return;
			}
		}

		private void Patch(Transform list)
		{
			done = list;
			Transform last = null;
			int n = 0;
			foreach (Transform row in list)
			{
				if (row.GetComponent<FunSetting>() == null) continue;
				Place(row, n++);
				last = row;
			}
			if (last == null) return;
			GameObject tag = Instantiate(last.gameObject, list, false);
			tag.name = "FunSettingTag";
			FunSetting fun = tag.GetComponent<FunSetting>();
			check = fun.checkMark;
			fun.lockedText.SetActive(false);
			fun.unlockedText.SetActive(true);
			foreach (MonoBehaviour b in fun.unlockedText.GetComponents<MonoBehaviour>())
				if (b != null && b.GetType().Name.Contains("Locali")) DestroyImmediate(b);
			TMP_Text text = fun.unlockedText.GetComponent<TMP_Text>();
			if (text != null) text.text = "Tag Mode";
			DestroyImmediate(fun);
			StandardMenuButton button = tag.GetComponent<StandardMenuButton>();
			if (button != null)
			{
				button.OnPress = new UnityEngine.Events.UnityEvent();
				button.OnPress.AddListener(() => FunSettings.Tag = !FunSettings.Tag);
			}
			Place(tag.transform, n);
			check.SetActive(FunSettings.Tag);
		}

		private static void Place(Transform row, int i)
		{
			RectTransform rect = row as RectTransform;
			if (rect != null) rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, Top - Step * i);
			row.localScale = Vector3.one * Scale;
		}
	}
}
