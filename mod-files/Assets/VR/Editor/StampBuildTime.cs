using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

// Gives the app the mod's version number (shown in the Quest's app list).
public class StampBuildTime : IPreprocessBuildWithReport
{
    private const int Major = 1, Minor = 6;

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        PlayerSettings.bundleVersion = Major + "." + Minor;
        PlayerSettings.Android.bundleVersionCode = Major * 100 + Minor;
    }
}
