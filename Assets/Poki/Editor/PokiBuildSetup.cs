using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Applies the WebGL settings Poki asks for. Runs once automatically the first time this project
/// opens with the script, and can be re-run any time from the menu: Poki > Apply Poki WebGL Settings.
/// </summary>
[InitializeOnLoad]
public static class PokiBuildSetup
{
    public const string TemplateName = "PROJECT:Poki";
    private const string ShopScenePath = "Assets/MyAssets/Scene/CoinShop.unity";
    private const string AppliedKeyPrefix = "PokiBuildSetup.Applied.";

    static PokiBuildSetup()
    {
        // Every time the editor loads: keep Unity's own analytics off (see DisableUnityAnalytics).
        EditorApplication.delayCall += () => DisableUnityAnalytics(false);

        string key = AppliedKeyPrefix + Application.dataPath;
        if (EditorPrefs.GetBool(key, false)) return;

        EditorApplication.delayCall += () =>
        {
            Apply();
            EditorPrefs.SetBool(key, true);
        };
    }

    [MenuItem("Poki/Apply Poki WebGL Settings")]
    public static void Apply()
    {
        // Poki template loads and initialises the Poki SDK before the game.
        PlayerSettings.WebGL.template = TemplateName;

        // Poki compresses files on their own CDN, so builds must be uncompressed.
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.decompressionFallback = false;

        // Cache game data in the browser so returning players load faster.
        PlayerSettings.WebGL.dataCaching = true;

        // Poki does not allow in-app purchases: keep the IAP coin shop out of the build.
        // (Build Settings are shared by all platforms; tick CoinShop again before a mobile build.)
        bool shopDisabled = false;
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        foreach (EditorBuildSettingsScene scene in scenes)
        {
            if (scene.path == ShopScenePath && scene.enabled)
            {
                scene.enabled = false;
                shopDisabled = true;
            }
        }
        if (shopDisabled) EditorBuildSettings.scenes = scenes;

        DisableUnityAnalytics(true);

        AssetDatabase.SaveAssets();

        Debug.Log("[Poki] WebGL settings applied: template = Poki, compression = Disabled, data caching = On"
                  + (shopDisabled ? ", CoinShop scene unticked in Build Settings." : "."));
    }

    /// <summary>
    /// Unity Analytics (legacy, on by default in new projects) makes the WebGL build call
    /// cdp.cloud.unity3d.com and config.uca.cloud.unity3d.com and send device data to Unity.
    /// Poki doesn't want third-party tracking in games (and handles privacy consent itself), so it is switched off.
    /// Crash and performance reporting are kept off too. Reflection is used so this compiles whether or not the
    /// Unity Connect editor module is present.
    /// </summary>
    public static void DisableUnityAnalytics(bool log)
    {
        bool changed = false;
        changed |= SetStatic("UnityEditor.Analytics.AnalyticsSettings", "enabled", false);
        changed |= SetStatic("UnityEditor.Analytics.AnalyticsSettings", "initializeOnStartup", false);
        changed |= SetStatic("UnityEditor.Analytics.PerformanceReportingSettings", "enabled", false);
        changed |= SetStatic("UnityEditor.CrashReporting.CrashReportingSettings", "enabled", false);
        if (changed || log)
            Debug.Log("[Poki] Unity Analytics / crash / performance reporting are off (no requests to cloud.unity3d.com).");
    }

    private static bool SetStatic(string typeName, string property, bool value)
    {
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = asm.GetType(typeName, false);
            if (t == null) continue;
            PropertyInfo p = t.GetProperty(property, BindingFlags.Public | BindingFlags.Static);
            if (p == null || !p.CanWrite) return false;
            try
            {
                object current = p.GetValue(null, null);
                if (current is bool && (bool)current == value) return false;
                p.SetValue(null, value, null);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Poki] Could not set " + typeName + "." + property + ": " + e.Message);
                return false;
            }
        }
        return false;
    }
}

/// <summary>Warns when a WebGL build is made without the Poki template (the SDK would not load).</summary>
public class PokiBuildCheck : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.WebGL) return;

        PokiBuildSetup.DisableUnityAnalytics(true);

#if PLATFORM_POKI
        if (PlayerSettings.WebGL.template != PokiBuildSetup.TemplateName)
        {
            Debug.LogWarning("[Poki] The WebGL template is '" + PlayerSettings.WebGL.template +
                             "', so the Poki SDK will not be loaded. Use Poki > Apply Poki WebGL Settings.");
        }
#endif
    }
}
