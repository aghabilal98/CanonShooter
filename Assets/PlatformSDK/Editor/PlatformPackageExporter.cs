using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Exports the complete Multi-Platform WebGL SDK & Build System into a standalone .unitypackage
/// that can be imported into any other Unity project for instant support of Poki, CrazyGames, and GamePix.
/// </summary>
public static class PlatformPackageExporter
{
    public const string CompletePackageName = "Universal_WebGL_SDK_Poki_CrazyGames_GamePix.unitypackage";
    public const string CorePackageName = "WebGL_PlatformBuildHub_Core.unitypackage";

    [MenuItem("Build System/Export .unitypackage (Complete All-in-One Bundle)", false, 100)]
    public static void ExportCompleteBundle()
    {
        string exportPath = Path.Combine(Directory.GetCurrentDirectory(), CompletePackageName);

        List<string> assetPaths = new List<string>
        {
            "Assets/PlatformSDK",
            "Assets/Poki",
            "Assets/CrazySDK",
            "Assets/GamePix",
            "Assets/Plugins/crazySDK.jslib",
            "Assets/Plugins/GamePixBridge.jslib",
            "Assets/WebGLTemplates/Poki",
            "Assets/WebGLTemplates/CrazyGames",
            "Assets/WebGLTemplates/GamePix"
        };

        // Filter out paths that might not exist
        string[] validPaths = assetPaths.Where(p => File.Exists(p) || Directory.Exists(p)).ToArray();

        Debug.Log($"[PlatformPackageExporter] Packaging {validPaths.Length} components into '{CompletePackageName}'...");
        AssetDatabase.ExportPackage(validPaths, exportPath, ExportPackageOptions.Recurse);

        if (File.Exists(exportPath))
        {
            FileInfo fileInfo = new FileInfo(exportPath);
            Debug.Log($"[PlatformPackageExporter] Complete Package successfully created! Size: {fileInfo.Length / (1024f * 1024f):F2} MB. Path: {exportPath}");
            EditorUtility.RevealInFinder(exportPath);
        }
        else
        {
            Debug.LogError("[PlatformPackageExporter] Failed to export package.");
        }
    }

    [MenuItem("Build System/Export .unitypackage (Core System Only)", false, 101)]
    public static void ExportCoreTool()
    {
        string exportPath = Path.Combine(Directory.GetCurrentDirectory(), CorePackageName);

        List<string> assetPaths = new List<string>
        {
            "Assets/PlatformSDK",
            "Assets/Poki/Scripts/PokiManager.cs",
            "Assets/Poki/Plugins/PokiBridge.jslib",
            "Assets/Plugins/GamePixBridge.jslib",
            "Assets/WebGLTemplates/Poki",
            "Assets/WebGLTemplates/CrazyGames",
            "Assets/WebGLTemplates/GamePix"
        };

        string[] validPaths = assetPaths.Where(p => File.Exists(p) || Directory.Exists(p)).ToArray();

        AssetDatabase.ExportPackage(validPaths, exportPath, ExportPackageOptions.Recurse);
        Debug.Log($"[PlatformPackageExporter] Core Tool Package created at: {exportPath}");
        EditorUtility.RevealInFinder(exportPath);
    }
}
