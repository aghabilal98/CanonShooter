using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Unified Platform Build Hub for Sphere Harmony / WebGL.
/// Supports 1-click switching, configuration, and building for:
/// - Poki
/// - CrazyGames (v3 SDK)
/// - GamePix
/// </summary>
[InitializeOnLoad]
public class PlatformBuildHub : EditorWindow
{
    private const string FirstImportKey = "PlatformBuildHub_FirstImportShown_v1";

    static PlatformBuildHub()
    {
        EditorApplication.delayCall += CheckFirstImport;
    }

    private static void CheckFirstImport()
    {
        string projectKey = FirstImportKey + "_" + Application.dataPath.GetHashCode();
        if (!EditorPrefs.GetBool(projectKey, false))
        {
            EditorPrefs.SetBool(projectKey, true);
            EditorApplication.delayCall += () =>
            {
                Open();
                Debug.Log("[PlatformBuildHub] Universal WebGL SDK (Poki, CrazyGames, GamePix) successfully installed! Access anytime via Tools > Platform Build Hub.");
            };
        }
    }
    private const string SymbolPoki = "PLATFORM_POKI";
    private const string SymbolCrazyGames = "PLATFORM_CRAZYGAMES";
    private const string SymbolGamePix = "PLATFORM_GAMEPIX";
    private const string SymbolWeb = "PLATFORM_WEB";
    private const string SymbolYouTube = "PLATFORM_YOUTUBE";

    private const string TemplatePoki = "PROJECT:Poki";
    private const string TemplateCrazyGames = "PROJECT:CrazyGames";
    private const string TemplateGamePix = "PROJECT:GamePix";
    private const string TemplateWeb = "PROJECT:Web";
    private const string TemplateYouTube = "PROJECT:YouTube";

    private const string ShopScenePath = "Assets/MyAssets/Scene/CoinShop.unity";
    private const string DefaultBuildsDir = "Builds";

    private Vector2 scrollPos;
    private bool autoRunAfterBuild = false;
    private int selectedPortalTab = 0;
    private Camera portalCaptureCamera;
    private bool showPortalCreatives = true;

    [MenuItem("Build System/Platform Build Hub", false, 0)]
    [MenuItem("Tools/Platform Build Hub", false, 0)]
    [MenuItem("Window/Platform Build Hub", false, 1000)]
    public static void Open()
    {
        var window = GetWindow<PlatformBuildHub>("Platform Build Hub");
        window.minSize = new Vector2(540, 720);
        window.Show();
    }

    [MenuItem("Build System/Portal Creatives Generator", false, 80)]
    [MenuItem("Tools/Portal Creatives Generator", false, 80)]
    public static void OpenPortalCreatives()
    {
        var window = GetWindow<PlatformBuildHub>("Platform Build Hub");
        window.minSize = new Vector2(540, 720);
        window.showPortalCreatives = true;
        window.Show();
    }

    // ---------------------------------------------------------------- Quick Menu Switches

    [MenuItem("Build System/Switch Platform/Poki", false, 20)]
    public static void SwitchToPoki()
    {
        ApplyPlatform(PlatformType.Poki);
    }

    [MenuItem("Build System/Switch Platform/CrazyGames", false, 21)]
    public static void SwitchToCrazyGames()
    {
        ApplyPlatform(PlatformType.CrazyGames);
    }

    [MenuItem("Build System/Switch Platform/GamePix", false, 22)]
    public static void SwitchToGamePix()
    {
        ApplyPlatform(PlatformType.GamePix);
    }

    // ---------------------------------------------------------------- Quick Menu Builds

    [MenuItem("Build System/Build/Build Poki", false, 40)]
    public static void BuildPoki()
    {
        BuildForPlatform(PlatformType.Poki, false);
    }

    [MenuItem("Build System/Build/Build CrazyGames", false, 41)]
    public static void BuildCrazyGames()
    {
        BuildForPlatform(PlatformType.CrazyGames, false);
    }

    [MenuItem("Build System/Build/Build GamePix", false, 42)]
    public static void BuildGamePix()
    {
        BuildForPlatform(PlatformType.GamePix, false);
    }

    [MenuItem("Build System/Build/Build All Platforms (Batch)", false, 60)]
    public static void BuildAllBatch()
    {
        BuildAllPlatforms();
    }

    // ---------------------------------------------------------------- GUI

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        DrawHeader();
        EditorGUILayout.Space(12);

        PlatformType current = DetectCurrentPlatform();

        DrawPlatformCard(PlatformType.Poki, "Poki", "Uncompressed WebGL + Poki SDK v2 bridge", TemplatePoki, current == PlatformType.Poki);
        EditorGUILayout.Space(10);

        DrawPlatformCard(PlatformType.CrazyGames, "CrazyGames", "Brotli WebGL + CrazyGames SDK v3 bridge", TemplateCrazyGames, current == PlatformType.CrazyGames);
        EditorGUILayout.Space(10);

        DrawPlatformCard(PlatformType.GamePix, "GamePix", "Minimal WebGL + GamePix official SDK", TemplateGamePix, current == PlatformType.GamePix);
        EditorGUILayout.Space(15);

        DrawBatchAndUtilitySection();
        EditorGUILayout.Space(12);

        DrawPortalCreativesSection();
        EditorGUILayout.Space(12);

        DrawDiagnosticsSection();

        EditorGUILayout.EndScrollView();
    }

    private void DrawHeader()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUILayout.Label("WebGL Multi-Platform Build Hub", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Easily switch configurations and generate builds for Poki, CrazyGames, and GamePix.", EditorStyles.wordWrappedMiniLabel);

        PlatformType current = DetectCurrentPlatform();
        Color origColor = GUI.color;
        GUI.color = Color.cyan;
        EditorGUILayout.LabelField($"Active Target Platform: {current.ToString().ToUpper()}", EditorStyles.boldLabel);
        GUI.color = origColor;
        EditorGUILayout.EndVertical();
    }

    private void DrawPlatformCard(PlatformType platform, string title, string description, string template, bool isActive)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.BeginHorizontal();
        GUILayout.Label(title, EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();

        if (isActive)
        {
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = Color.green;
            GUILayout.Box(" ACTIVE PLATFORM ", EditorStyles.miniButton);
            GUI.backgroundColor = prev;
        }
        else
        {
            if (GUILayout.Button("Switch to " + title, GUILayout.Width(130)))
            {
                ApplyPlatform(platform);
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField(description, EditorStyles.miniLabel);
        EditorGUILayout.LabelField($"WebGL Template: {template}", EditorStyles.miniLabel);

        EditorGUILayout.Space(4);
        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button($"Build {title}"))
        {
            BuildForPlatform(platform, false);
        }

        if (GUILayout.Button($"Build & Run"))
        {
            BuildForPlatform(platform, true);
        }

        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private void DrawBatchAndUtilitySection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUILayout.Label("Batch & Build Settings", EditorStyles.boldLabel);

        autoRunAfterBuild = EditorGUILayout.Toggle("Auto Run After Build", autoRunAfterBuild);

        EditorGUILayout.Space(6);
        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("Build All 3 Platforms (Batch)"))
        {
            BuildAllPlatforms();
        }

        if (GUILayout.Button("Open Builds Folder"))
        {
            string fullPath = Path.GetFullPath(DefaultBuildsDir);
            if (!Directory.Exists(fullPath)) Directory.CreateDirectory(fullPath);
            EditorUtility.RevealInFinder(fullPath);
        }

        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4);
        if (GUILayout.Button("📦 Export All-in-One .unitypackage (For Other Projects)", GUILayout.Height(26)))
        {
            PlatformPackageExporter.ExportCompleteBundle();
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawPortalCreativesSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("🎨 WebGL Portal Creatives & Marketing Suite", EditorStyles.boldLabel);
        if (GUILayout.Button(showPortalCreatives ? "Hide" : "Show", GUILayout.Width(60)))
        {
            showPortalCreatives = !showPortalCreatives;
        }
        EditorGUILayout.EndHorizontal();

        if (!showPortalCreatives)
        {
            EditorGUILayout.EndVertical();
            return;
        }

        EditorGUILayout.LabelField("Generate, format, and validate portal listing graphics according to official Poki, CrazyGames, and GamePix developer guidelines.", EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.Space(6);

        selectedPortalTab = GUILayout.Toolbar(selectedPortalTab, new string[] { "All Portals (16)", "Poki (6)", "CrazyGames (5)", "GamePix (5)" });
        EditorGUILayout.Space(6);

        EditorGUILayout.BeginHorizontal();
        portalCaptureCamera = (Camera)EditorGUILayout.ObjectField("Capture Camera", portalCaptureCamera, typeof(Camera), true);
        if (portalCaptureCamera == null) portalCaptureCamera = Camera.main;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4);
        EditorGUILayout.BeginHorizontal();
        Color origColor = GUI.color;
        GUI.color = new Color(0.6f, 1f, 0.6f);
        if (GUILayout.Button("Capture & Generate All (Current Scene)", GUILayout.Height(28)))
        {
            PlatformSDK.Editor.PlatformCreativesGenerator.CaptureAllFromCamera(portalCaptureCamera);
        }
        GUI.color = origColor;
        if (GUILayout.Button("Open Creatives Folder", GUILayout.Width(160), GUILayout.Height(28)))
        {
            PlatformSDK.Editor.PlatformCreativesGenerator.OpenCreativesDirectory();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(8);

        string filterPortal = selectedPortalTab == 1 ? "Poki" :
                              selectedPortalTab == 2 ? "CrazyGames" :
                              selectedPortalTab == 3 ? "GamePix" : null;

        foreach (var spec in PlatformSDK.Editor.PlatformCreativesGenerator.AllSpecs)
        {
            if (filterPortal != null && spec.portalName != filterPortal) continue;

            DrawPortalSpecCard(spec);
            EditorGUILayout.Space(4);
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawPortalSpecCard(PlatformSDK.Editor.PortalCreativeSpec spec)
    {
        EditorGUILayout.BeginVertical("box");

        EditorGUILayout.BeginHorizontal();
        Color prevColor = GUI.color;
        GUI.color = spec.portalName == "Poki" ? new Color(0.4f, 0.8f, 1f) :
                    spec.portalName == "CrazyGames" ? new Color(1f, 0.5f, 0.7f) : new Color(0.5f, 1f, 0.6f);
        GUILayout.Box(spec.portalName.ToUpper(), GUILayout.Width(95), GUILayout.Height(20));
        GUI.color = prevColor;

        EditorGUILayout.LabelField($"{spec.displayName}  ({spec.width} x {spec.height})", EditorStyles.boldLabel);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField(spec.description, EditorStyles.wordWrappedMiniLabel);

        var validation = PlatformSDK.Editor.PlatformCreativesGenerator.ValidateCreative(spec);

        EditorGUILayout.Space(2);
        EditorGUILayout.BeginHorizontal();

        GUI.color = validation.isValid ? new Color(0.4f, 1f, 0.4f) :
                    validation.type == MessageType.Warning ? new Color(1f, 0.8f, 0.3f) : new Color(1f, 0.4f, 0.4f);
        GUILayout.Box(validation.isValid ? $"COMPLIANT: {validation.message}" : validation.message, GUILayout.Height(22), GUILayout.ExpandWidth(true));
        GUI.color = prevColor;

        if (GUILayout.Button("Capture Camera", GUILayout.Width(115), GUILayout.Height(22)))
        {
            PlatformSDK.Editor.PlatformCreativesGenerator.CaptureCameraCreative(portalCaptureCamera, spec);
        }

        if (GUILayout.Button("Import Image...", GUILayout.Width(105), GUILayout.Height(22)))
        {
            string sourceFile = EditorUtility.OpenFilePanel($"Select Image for {spec.displayName}", "", "png,jpg,jpeg");
            if (!string.IsNullOrEmpty(sourceFile) && File.Exists(sourceFile))
            {
                byte[] data = File.ReadAllBytes(sourceFile);
                Texture2D loaded = new Texture2D(2, 2);
                if (loaded.LoadImage(data))
                {
                    PlatformSDK.Editor.PlatformCreativesGenerator.FormatAndSaveCreative(loaded, spec);
                    UnityEngine.Object.DestroyImmediate(loaded);
                }
            }
        }

        if (PlatformSDK.Editor.PlatformCreativesGenerator.DoesCreativeExist(spec))
        {
            if (GUILayout.Button("Ping", GUILayout.Width(45), GUILayout.Height(22)))
            {
                string assetPath = "Assets/PlatformSDK/PortalCreatives/" +
                    (spec.portalName == "Poki" ? PlatformSDK.Editor.PlatformCreativesGenerator.PokiFolder :
                     spec.portalName == "CrazyGames" ? PlatformSDK.Editor.PlatformCreativesGenerator.CrazyGamesFolder : PlatformSDK.Editor.PlatformCreativesGenerator.GamePixFolder) +
                    "/" + spec.filename;
                var obj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath);
                if (obj != null) EditorGUIUtility.PingObject(obj);
            }
        }

        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }

    private void DrawDiagnosticsSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUILayout.Label("System Diagnostics", EditorStyles.boldLabel);

        bool pokiTmpl = Directory.Exists("Assets/WebGLTemplates/Poki");
        bool crazyTmpl = Directory.Exists("Assets/WebGLTemplates/CrazyGames");
        bool gpxTmpl = Directory.Exists("Assets/WebGLTemplates/GamePix");
        bool pokiBridge = File.Exists("Assets/Poki/Plugins/PokiBridge.jslib");
        bool crazyBridge = File.Exists("Assets/Plugins/crazySDK.jslib") && Directory.Exists("Assets/CrazySDK");
        bool gpxBridge = File.Exists("Assets/Plugins/GamePixBridge.jslib");
        bool gpxSdk = Directory.Exists("Assets/GamePix");

        DrawCheck("Poki Template", pokiTmpl);
        DrawCheck("CrazyGames Template", crazyTmpl);
        DrawCheck("GamePix Template", gpxTmpl);
        DrawCheck("Poki JS Bridge", pokiBridge);
        DrawCheck("CrazyGames Official SDK", crazyBridge);
        DrawCheck("GamePix JS Bridge", gpxBridge);
        DrawCheck("GamePix SDK Folder", gpxSdk);

        string symbols = GetSymbols();
        EditorGUILayout.LabelField("Current Scripting Defines:", symbols, EditorStyles.miniLabel);

        EditorGUILayout.EndVertical();
    }

    private void DrawCheck(string label, bool ok)
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(label, GUILayout.Width(220));
        Color prev = GUI.color;
        GUI.color = ok ? Color.green : Color.red;
        EditorGUILayout.LabelField(ok ? "Installed" : "Missing", EditorStyles.boldLabel);
        GUI.color = prev;
        EditorGUILayout.EndHorizontal();
    }

    // ---------------------------------------------------------------- Platform Switch Logic

    public static void ApplyPlatform(PlatformType platform)
    {
        Debug.Log($"[PlatformBuildHub] Configuring project for: {platform}...");

        // Ensure active build target is WebGL
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
        }

        // 1. Scripting Define Symbols
        SetPlatformSymbol(platform);

        // 2. WebGL Template & Platform-specific settings
        switch (platform)
        {
            case PlatformType.Poki:
                PlayerSettings.WebGL.template = TemplatePoki;
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
                PlayerSettings.WebGL.decompressionFallback = false;
                PlayerSettings.WebGL.dataCaching = true;
                break;

            case PlatformType.CrazyGames:
                PlayerSettings.WebGL.template = TemplateCrazyGames;
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
                // CrazyGames serves the .br files with Content-Encoding itself and rejects .unityweb (fallback) uploads
                PlayerSettings.WebGL.decompressionFallback = false;
                PlayerSettings.WebGL.dataCaching = true;
                break;

            case PlatformType.GamePix:
                PlayerSettings.WebGL.template = TemplateGamePix;
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
                PlayerSettings.WebGL.dataCaching = true;
                break;

            case PlatformType.Web:
                // Any static host (no portal SDK): gzip with the decompression fallback runs without server headers
                PlayerSettings.WebGL.template = TemplateWeb;
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.dataCaching = true;
                break;

            case PlatformType.YouTube:
                // YouTube Playables (and the Yoola checker): Brotli keeps the initial download under the
                // recommended 15 MiB (gzip was 18.7); the fallback decompresses in JS, so no server headers are needed
                PlayerSettings.WebGL.template = TemplateYouTube;
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.dataCaching = true;
                break;
        }

        // 3. Keep CoinShop scene disabled for web platforms without IAP
        DisableScene(ShopScenePath);

        // 4. Disable Unity Analytics
        PokiBuildSetup.DisableUnityAnalytics(false);

        AssetDatabase.SaveAssets();
        Debug.Log($"[PlatformBuildHub] Successfully switched to {platform}. Template = {PlayerSettings.WebGL.template}, Compression = {PlayerSettings.WebGL.compressionFormat}.");
    }

    public static void BuildForPlatform(PlatformType platform, bool autoRun)
    {
        ApplyPlatform(platform);

        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
        {
            EditorUtility.DisplayDialog("Build Error", "WebGL build support module is not installed in this Unity editor.", "OK");
            return;
        }

        string outDir = Path.Combine(DefaultBuildsDir, $"WebGL_{platform}");
        if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);

        string[] scenes = GetActiveScenes();
        if (scenes.Length == 0)
        {
            EditorUtility.DisplayDialog("Build Error", "No enabled scenes found in Build Settings!", "OK");
            return;
        }

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outDir,
            target = BuildTarget.WebGL,
            options = autoRun ? BuildOptions.AutoRunPlayer : BuildOptions.None
        };

        Debug.Log($"[PlatformBuildHub] Starting WebGL build for {platform} at '{outDir}'...");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[PlatformBuildHub] Build Succeeded for {platform}! Size: {summary.totalSize / (1024f * 1024f):F2} MB. Path: {outDir}");
            EditorUtility.RevealInFinder(outDir);
        }
        else
        {
            Debug.LogError($"[PlatformBuildHub] Build failed for {platform} with status: {summary.result}");
        }
    }

    public static void BuildAllPlatforms()
    {
        Debug.Log("[PlatformBuildHub] Starting batch build for all platforms (Poki, CrazyGames, GamePix)...");
        BuildForPlatform(PlatformType.Poki, false);
        BuildForPlatform(PlatformType.CrazyGames, false);
        BuildForPlatform(PlatformType.GamePix, false);
        Debug.Log("[PlatformBuildHub] Batch build process completed!");
    }

    // ---------------------------------------------------------------- Utilities

    public static PlatformType DetectCurrentPlatform()
    {
        string symbols = GetSymbols();
        if (symbols.Contains(SymbolCrazyGames)) return PlatformType.CrazyGames;
        if (symbols.Contains(SymbolGamePix)) return PlatformType.GamePix;
        if (symbols.Contains(SymbolWeb)) return PlatformType.Web;
        if (symbols.Contains(SymbolYouTube)) return PlatformType.YouTube;
        return PlatformType.Poki;
    }

    private static void SetPlatformSymbol(PlatformType platform)
    {
        var symbolsList = GetSymbols().Split(';').Select(s => s.Trim()).Where(s => !string.IsNullOrEmpty(s)).ToList();

        symbolsList.Remove(SymbolPoki);
        symbolsList.Remove(SymbolCrazyGames);
        symbolsList.Remove(SymbolGamePix);
        symbolsList.Remove(SymbolWeb);
        symbolsList.Remove(SymbolYouTube);

        switch (platform)
        {
            case PlatformType.Poki:
                symbolsList.Add(SymbolPoki);
                break;
            case PlatformType.CrazyGames:
                symbolsList.Add(SymbolCrazyGames);
                break;
            case PlatformType.GamePix:
                symbolsList.Add(SymbolGamePix);
                break;
            case PlatformType.Web:
                symbolsList.Add(SymbolWeb);
                break;
            case PlatformType.YouTube:
                symbolsList.Add(SymbolYouTube);
                break;
        }

        string result = string.Join(";", symbolsList);
        SetSymbols(result);
    }

    private static string GetSymbols()
    {
#if UNITY_2023_1_OR_NEWER
        return PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.WebGL);
#else
        return PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL);
#endif
    }

    private static void SetSymbols(string symbols)
    {
#if UNITY_2023_1_OR_NEWER
        PlayerSettings.SetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.WebGL, symbols);
#else
        PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL, symbols);
#endif
    }

    private static void DisableScene(string path)
    {
        bool changed = false;
        var scenes = EditorBuildSettings.scenes;
        foreach (var scene in scenes)
        {
            if (scene.path == path && scene.enabled)
            {
                scene.enabled = false;
                changed = true;
            }
        }
        if (changed) EditorBuildSettings.scenes = scenes;
    }

    private static string[] GetActiveScenes()
    {
        return EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
    }
}
