using UnityEngine;

// Lighting Tuner (a tester, 11-26): the High Graphics lighting's numbers as
// sliders. Open it in Unity from the menu Baldi > Lighting Tuner (it is the
// file Resources/VR/LightingTune), press Play, walk into the school and drag
// the sliders: the lighting changes live. Changes made while playing are kept
// (this is a saved file, not part of the scene), and the next build uses them.
[CreateAssetMenu(menuName = "Baldi/Lighting Tune", fileName = "LightingTune")]
public class LightingTune : ScriptableObject
{
    [Header("Test in Unity")]
    [Tooltip("While playing in Unity, always use the High Graphics lighting, whatever the Lighting page says.")]
    public bool forceHighGraphics = true;
    [Tooltip("When you press Play in Unity, skip the menus and start a game in the school by itself.")]
    public bool startInSchool = true;

    [Header("Light")]
    [Tooltip("How bright everything is. 1 = normal.")]
    [Range(0f, 3f)] public float brightness = 1f;
    [Tooltip("Light that is there even in a dark room.")]
    [Range(0f, 1f)] public float darkRoomLight = 0.12f;
    [Tooltip("How much each room's own light counts.")]
    [Range(0f, 1.5f)] public float roomLight = 0.5f;
    [Tooltip("Bright pools of light right under the lamps.")]
    [Range(0f, 1f)] public float lampPools = 0.3f;
    [Tooltip("Colour of the light. White = normal. Try a little orange for warm, a little blue for cold.")]
    public Color lightColour = Color.white;

    [Header("Shadows")]
    [Tooltip("Soft shadows low on the walls, under the ceiling and in ceiling corners. 0 = none, 1 = normal.")]
    [Range(0f, 2f)] public float cornerShadows = 1f;

    [Header("Shine")]
    [Tooltip("Lamp reflections on the floor.")]
    [Range(0f, 3f)] public float floorShine = 0.9f;
    [Tooltip("Shine on the floor when you look along it.")]
    [Range(0f, 1.5f)] public float floorSheen = 0.3f;
    [Tooltip("Gloss on the walls. 1 = normal.")]
    [Range(0f, 4f)] public float wallGloss = 1f;
    [Tooltip("Small = big blurry reflections. Big = small sharp ones, like a mirror.")]
    [Range(2f, 128f)] public float shineSharpness = 16f;

    [Header("Colour glow")]
    [Tooltip("How strongly coloured things (red lockers, doors) glow on the floor. 1 = normal.")]
    [Range(0f, 5f)] public float colourGlow = 1f;

    [Header("Textures")]
    [Tooltip("1 = smooth textures, 0 = the game's blocky pixels.")]
    [Range(0f, 1f)] public float smoothness = 1f;

    [Header("Screen effects")]
    [Tooltip("Rainbow red/blue edges toward the sides of the view.")]
    [Range(0f, 0.5f)] public float rainbowEdges = 0.09f;
    [Tooltip("Blur when turning the camera (not in full VR).")]
    [Range(0f, 2f)] public float motionBlur = 0.5f;

    [Header("Metal")]
    [Tooltip("How much everything looks like shiny, smooth metal: 0 = normal, 1 = polished metal mirror.")]
    [Range(0f, 1f)] public float metal = 0.25f;   // 0.7 was too much (12-18)

    [Header("Baldi")]
    [Tooltip("How thick everyone is: the layers behind each character and item, one solid side. 0 = flat, 3.5 = the default, 20 = super thick. (Nothing is stretched.) Changes live while playing in Unity.")]
    [Range(0f, 20f)] public float baldiWidth = 3.5f;   // (name kept so the saved setting stays) = thickness

    [ContextMenu("Reset to High Graphics defaults")]
    public void ResetToDefaults()
    {
        LightingTune fresh = CreateInstance<LightingTune>();
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(fresh), this);
        DestroyImmediate(fresh);
    }
}
