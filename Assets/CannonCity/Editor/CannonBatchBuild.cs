using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// Portal builds without clicking through menus.
    /// Headless (editor closed):
    /// Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod CannonCity.EditorTools.CannonBatchBuild.BuildAll
    /// (or BuildPoki / BuildCrazyGames / BuildYouTube / BuildWeb for one portal).
    /// Open editor: create Temp/CannonBuild/crazygames.trigger (or poki, youtube, web, all); the next script reload starts it.
    /// Same settings as Build System > Build (PlatformBuildHub). Result lines go to the log and are appended to
    /// Temp/CannonBuild/result.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class CannonBatchBuild
    {
        private const string TriggerDir = "Temp/CannonBuild";

        static CannonBatchBuild()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += CheckTriggers;
        }

        public static void BuildCrazyGames() => BuildAndExit(PlatformType.CrazyGames);

        public static void BuildPoki() => BuildAndExit(PlatformType.Poki);

        /// <summary>
        /// A Poki build for testing with the "BuildTimes" code optimization: bigger, but the Emscripten link needs far
        /// less memory (use it when other editors leave too little; ship builds use DiskSize).
        /// </summary>
        public static void BuildPokiTest() => BuildAndExit(PlatformType.Poki, "BuildTimes");

        /// <summary>
        /// A development Poki build with full exception stack traces, for hunting a runtime error the release build only
        /// reports as a bare NullReferenceException. Goes to Builds/WebGL_PokiDebug (served on port 8777); the project's
        /// own exception setting is put back afterwards.
        /// </summary>
        public static void BuildPokiDebug()
        {
            WebGLExceptionSupport before = PlayerSettings.WebGL.exceptionSupport;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithStacktrace;
            bool ok;
            try
            {
                ok = Build(PlatformType.Poki, "BuildTimes", "WebGL_PokiDebug", BuildOptions.Development);
            }
            finally
            {
                PlayerSettings.WebGL.exceptionSupport = before;
                AssetDatabase.SaveAssets();
            }
            if (!ok && Application.isBatchMode) EditorApplication.Exit(1);
        }

        /// <summary>No portal SDK, gzip with decompression fallback: for hosts that just take the files (e.g. Yoola).</summary>
        public static void BuildWeb() => BuildAndExit(PlatformType.Web);

        /// <summary>YouTube Playables SDK build (checked with the Yoola Games tester).</summary>
        public static void BuildYouTube() => BuildAndExit(PlatformType.YouTube);

        /// <summary>
        /// The three launch portals in one editor run. A failed portal does not stop the others; the run exits with 1
        /// if any failed. The YouTube build still needs Tools/youtube_split_build.py afterwards.
        /// </summary>
        public static void BuildAll()
        {
            bool ok = true;
            foreach (PlatformType platform in new[] { PlatformType.Poki, PlatformType.CrazyGames, PlatformType.YouTube })
                ok &= Build(platform);
            // Leave the project on the main portal (template, define, no compression), not on the last one built
            PlatformBuildHub.ApplyPlatform(PlatformType.Poki);
            AssetDatabase.SaveAssets();
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        private static void BuildAndExit(PlatformType platform, string codeOptimization = "DiskSize")
        {
            if (!Build(platform, codeOptimization) && Application.isBatchMode) EditorApplication.Exit(1);
        }

        private static void CheckTriggers()
        {
            if (TryConsumeTrigger("crazygames")) Build(PlatformType.CrazyGames);
            else if (TryConsumeTrigger("poki")) Build(PlatformType.Poki);
            else if (TryConsumeTrigger("web")) Build(PlatformType.Web);
            else if (TryConsumeTrigger("youtube")) Build(PlatformType.YouTube);
            else if (TryConsumeTrigger("all")) BuildAll();
        }

        private static string DefineFor(PlatformType platform)
        {
            switch (platform)
            {
                case PlatformType.CrazyGames: return "PLATFORM_CRAZYGAMES";
                case PlatformType.Web: return "PLATFORM_WEB";
                case PlatformType.YouTube: return "PLATFORM_YOUTUBE";
                default: return "PLATFORM_POKI";
            }
        }

        private static bool TryConsumeTrigger(string name)
        {
            string path = Path.Combine(TriggerDir, name + ".trigger");
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }

        private static bool Build(PlatformType platform, string codeOptimization = "DiskSize", string folder = null,
            BuildOptions extra = BuildOptions.None)
        {
            PlatformBuildHub.ApplyPlatform(platform);
            // A per-user build setting, so it is not in the project files and has to be set again before every build
            CannonProjectSetup.ApplyWebGLCodeOptimization(codeOptimization);
            // The kits are generated from Assets/ThirdParty; rebuilding them keeps builds in step with the picks. Only
            // kits already made are refreshed: a kit lives in Resources, so everything it references ships in every
            // build, and M0's empty build has neither (make them from the Cannon City menu when the game needs them)
            if (File.Exists(UiKitBuilder.KitPath)) UiKitBuilder.Build();
            if (File.Exists(CityKitBuilder.KitPath)) CityKitBuilder.Build();
            if (File.Exists(FighterKitBuilder.KitPath)) FighterKitBuilder.Build();
            AssetDatabase.SaveAssets();

            string outDir = Path.Combine("Builds", folder ?? $"WebGL_{platform}");
            // Empty the folder rather than deleting it: a local test server running inside it keeps the folder
            // itself locked on Windows, which made Directory.Delete throw and abort the build
            if (Directory.Exists(outDir))
            {
                foreach (string dir in Directory.GetDirectories(outDir)) Directory.Delete(dir, true);
                foreach (string file in Directory.GetFiles(outDir)) File.Delete(file);
            }

            var options = new BuildPlayerOptions
            {
                scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path),
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = extra,
                // ApplyPlatform's define change is not picked up by a BuildPlayer in the same editor update
                // (the first CrazyGames build came out as Poki), so the portal define is passed to the player build directly
                extraScriptingDefines = new[] { DefineFor(platform) },
            };
            Debug.Log($"[CannonBatchBuild] Building {platform}: {string.Join(", ", options.scenes)} -> {outDir}");

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            string result = $"[CannonBatchBuild] {platform} result: {summary.result}, {summary.totalErrors} errors, " +
                            $"{summary.totalSize / (1024f * 1024f):F2} MB, {summary.totalTime.TotalMinutes:F1} min";
            Debug.Log(result);
            Directory.CreateDirectory(TriggerDir);
            File.AppendAllText(Path.Combine(TriggerDir, "result.txt"), result + Environment.NewLine);
            return summary.result == BuildResult.Succeeded;
        }
    }
}
