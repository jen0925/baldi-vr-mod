using UnityEngine;

// The options' Comfort page (made by LightingPage): ticks for comfort mode and
// snap turning (VR/Comfort.cs), and multiplayer (VR/Multiplayer.cs).
public class ComfortPage : MonoBehaviour
{
	public MenuToggle[] toggles;

	private void OnEnable()
	{
		if (toggles == null) return;
		if (toggles.Length > 0 && toggles[0] != null) toggles[0].Set(Comfort.Vignette);
		if (toggles.Length > 1 && toggles[1] != null) toggles[1].Set(Comfort.SnapTurn);
		if (toggles.Length > 2 && toggles[2] != null) toggles[2].Set(Multiplayer.On);
	}

	private void Update()
	{
		if (toggles == null) return;
		if (toggles.Length > 0 && toggles[0] != null && toggles[0].Value != Comfort.Vignette) Comfort.Vignette = toggles[0].Value;
		if (toggles.Length > 1 && toggles[1] != null && toggles[1].Value != Comfort.SnapTurn) Comfort.SnapTurn = toggles[1].Value;
		if (toggles.Length > 2 && toggles[2] != null && toggles[2].Value != Multiplayer.On) Multiplayer.On = toggles[2].Value;
	}
}
