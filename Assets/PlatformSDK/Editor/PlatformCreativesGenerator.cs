using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace PlatformSDK.Editor
{
    /// <summary>
    /// Specification definition for a WebGL portal creative asset (Poki, CrazyGames, GamePix).
    /// </summary>
    [Serializable]
    public class PortalCreativeSpec
    {
        public string id;
        public string displayName;
        public string portalName; // "Poki", "CrazyGames", "GamePix"
        public int width;
        public int height;
        public int maxFileSizeKB;
        public string filename;
        public string description;

        public PortalCreativeSpec(string id, string displayName, string portalName, int width, int height, int maxFileSizeKB, string filename, string description)
        {
            this.id = id;
            this.displayName = displayName;
            this.portalName = portalName;
            this.width = width;
            this.height = height;
            this.maxFileSizeKB = maxFileSizeKB;
            this.filename = filename;
            this.description = description;
        }
    }

    /// <summary>
    /// Validation result for a portal creative asset.
    /// </summary>
    public struct PortalValidationResult
    {
        public bool isValid;
        public string message;
        public MessageType type;
    }

    /// <summary>
    /// Utility to generate, capture, format, and validate WebGL portal creatives
    /// according to official Poki, CrazyGames, and GamePix developer portal guidelines.
    /// </summary>
    public static class PlatformCreativesGenerator
    {
        public const string RootCreativesPath = "Assets/PlatformSDK/PortalCreatives";
        public const string PokiFolder = "Poki";
        public const string CrazyGamesFolder = "CrazyGames";
        public const string GamePixFolder = "GamePix";

        public static readonly List<PortalCreativeSpec> AllSpecs = new List<PortalCreativeSpec>()
        {
            // Poki Developer Portal
            new PortalCreativeSpec("poki_icon", "Game Icon", "Poki", 512, 512, 1024, "poki_icon_512x512.png", "512x512 px square PNG icon. Clear centerpiece, no small text."),
            new PortalCreativeSpec("poki_cover_16_9", "16:9 Promo Thumbnail", "Poki", 1200, 675, 4096, "poki_cover_1200x675.png", "1200x675 px (16:9) primary featured game cover on Poki homepage."),
            new PortalCreativeSpec("poki_cover_4_3", "4:3 Promo Thumbnail", "Poki", 800, 600, 2048, "poki_cover_800x600.png", "800x600 px (4:3) secondary promo thumbnail for grid listings."),
            new PortalCreativeSpec("poki_shot_1", "Gameplay Screenshot 1", "Poki", 1920, 1080, 8192, "poki_screenshot_1_1920x1080.png", "1920x1080 px widescreen desktop gameplay in action."),
            new PortalCreativeSpec("poki_shot_2", "Gameplay Screenshot 2", "Poki", 1920, 1080, 8192, "poki_screenshot_2_1920x1080.png", "1920x1080 px widescreen level completion & star celebration."),
            new PortalCreativeSpec("poki_shot_3", "Gameplay Screenshot 3", "Poki", 1920, 1080, 8192, "poki_screenshot_3_1920x1080.png", "1920x1080 px widescreen puzzle mechanics & sorting action."),

            // CrazyGames Developer Portal
            new PortalCreativeSpec("crazy_icon", "Game Icon", "CrazyGames", 512, 512, 1024, "crazygames_icon_512x512.png", "512x512 px square PNG icon for CrazyGames home & search."),
            new PortalCreativeSpec("crazy_banner", "Cover Banner", "CrazyGames", 1200, 630, 4096, "crazygames_banner_1200x630.png", "1200x630 px (1.91:1) featured header banner across portal."),
            new PortalCreativeSpec("crazy_preview", "Preview Thumbnail", "CrazyGames", 800, 450, 2048, "crazygames_preview_800x450.png", "800x450 px (16:9) thumbnail for animated card hover preview."),
            new PortalCreativeSpec("crazy_shot_1", "Gameplay Screenshot 1", "CrazyGames", 1920, 1080, 8192, "crazygames_screenshot_1_1920x1080.png", "1920x1080 px full HD desktop gameplay showcase."),
            new PortalCreativeSpec("crazy_shot_2", "Gameplay Screenshot 2", "CrazyGames", 1920, 1080, 8192, "crazygames_screenshot_2_1920x1080.png", "1920x1080 px full HD victory progression screenshot."),

            // GamePix Developer Portal
            new PortalCreativeSpec("gamepix_icon", "Game Icon", "GamePix", 512, 512, 1024, "gamepix_icon_512x512.png", "512x512 px square PNG icon for GamePix catalog."),
            new PortalCreativeSpec("gamepix_cover_hd", "Full HD Cover Banner", "GamePix", 1920, 1080, 6144, "gamepix_cover_1920x1080.png", "1920x1080 px (16:9) main header banner on GamePix."),
            new PortalCreativeSpec("gamepix_cover_box", "Box Thumbnail", "GamePix", 800, 600, 2048, "gamepix_cover_800x600.png", "800x600 px (4:3) box cover thumbnail for game tile."),
            new PortalCreativeSpec("gamepix_shot_1", "Gameplay Screenshot 1", "GamePix", 1920, 1080, 8192, "gamepix_screenshot_1_1920x1080.png", "1920x1080 px full HD gameplay screenshot."),
            new PortalCreativeSpec("gamepix_shot_2", "Gameplay Screenshot 2", "GamePix", 1920, 1080, 8192, "gamepix_screenshot_2_1920x1080.png", "1920x1080 px full HD victory & progression screenshot.")
        };

        public static void EnsureDirectories()
        {
            string root = Path.Combine(Application.dataPath, "PlatformSDK", "PortalCreatives");
            string poki = Path.Combine(root, PokiFolder);
            string crazy = Path.Combine(root, CrazyGamesFolder);
            string gpix = Path.Combine(root, GamePixFolder);

            if (!Directory.Exists(root)) Directory.CreateDirectory(root);
            if (!Directory.Exists(poki)) Directory.CreateDirectory(poki);
            if (!Directory.Exists(crazy)) Directory.CreateDirectory(crazy);
            if (!Directory.Exists(gpix)) Directory.CreateDirectory(gpix);
        }

        public static string GetSpecFilePath(PortalCreativeSpec spec)
        {
            string subFolder = spec.portalName == "Poki" ? PokiFolder :
                               spec.portalName == "CrazyGames" ? CrazyGamesFolder : GamePixFolder;
            return Path.Combine(Application.dataPath, "PlatformSDK", "PortalCreatives", subFolder, spec.filename);
        }

        public static bool DoesCreativeExist(PortalCreativeSpec spec)
        {
            string path = GetSpecFilePath(spec);
            return File.Exists(path);
        }

        public static PortalValidationResult ValidateCreative(PortalCreativeSpec spec)
        {
            string fullPath = GetSpecFilePath(spec);
            if (!File.Exists(fullPath))
            {
                return new PortalValidationResult { isValid = false, message = "Not yet generated", type = MessageType.Warning };
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(fullPath);
                var tex = new Texture2D(2, 2);
                if (!tex.LoadImage(bytes))
                {
                    return new PortalValidationResult { isValid = false, message = "Invalid image file format", type = MessageType.Error };
                }

                if (tex.width != spec.width || tex.height != spec.height)
                {
                    return new PortalValidationResult
                    {
                        isValid = false,
                        message = $"Resolution mismatch: {tex.width}x{tex.height} (Required: {spec.width}x{spec.height})",
                        type = MessageType.Error
                    };
                }

                int sizeKB = bytes.Length / 1024;
                if (sizeKB > spec.maxFileSizeKB)
                {
                    return new PortalValidationResult
                    {
                        isValid = false,
                        message = $"File size too large: {sizeKB} KB (Max: {spec.maxFileSizeKB} KB)",
                        type = MessageType.Error
                    };
                }

                return new PortalValidationResult
                {
                    isValid = true,
                    message = $"Compliant ({tex.width}x{tex.height}, {sizeKB} KB)",
                    type = MessageType.Info
                };
            }
            catch (Exception ex)
            {
                return new PortalValidationResult { isValid = false, message = "Validation error: " + ex.Message, type = MessageType.Error };
            }
        }

        public static bool CaptureCameraCreative(Camera sourceCamera, PortalCreativeSpec spec)
        {
            if (sourceCamera == null) sourceCamera = Camera.main;
            if (sourceCamera == null)
            {
                Debug.LogError("[PlatformCreatives] No active camera found in scene to capture!");
                return false;
            }

            EnsureDirectories();
            string fullPath = GetSpecFilePath(spec);

            int targetW = spec.width;
            int targetH = spec.height;

            RenderTexture rt = new RenderTexture(targetW, targetH, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            var prevTarget = sourceCamera.targetTexture;
            sourceCamera.targetTexture = rt;

            sourceCamera.Render();

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(targetW, targetH, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, targetW, targetH), 0, 0);
            tex.Apply();

            sourceCamera.targetTexture = prevTarget;
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);

            byte[] pngData = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            File.WriteAllBytes(fullPath, pngData);
            AssetDatabase.Refresh();

            Debug.Log($"[PlatformCreatives] Captured creative '{spec.displayName}' -> {fullPath} ({targetW}x{targetH})");
            return true;
        }

        public static bool FormatAndSaveCreative(Texture2D sourceTex, PortalCreativeSpec spec)
        {
            if (sourceTex == null) return false;

            EnsureDirectories();
            string fullPath = GetSpecFilePath(spec);

            RenderTexture rt = RenderTexture.GetTemporary(spec.width, spec.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(sourceTex, rt);

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;

            Texture2D result = new Texture2D(spec.width, spec.height, TextureFormat.RGBA32, false);
            result.ReadPixels(new Rect(0, 0, spec.width, spec.height), 0, 0);
            result.Apply();

            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            byte[] bytes = result.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(result);

            File.WriteAllBytes(fullPath, bytes);
            AssetDatabase.Refresh();

            Debug.Log($"[PlatformCreatives] Saved creative for {spec.displayName} at {fullPath} ({spec.width}x{spec.height})");
            return true;
        }

        public static void CaptureAllFromCamera(Camera cam)
        {
            int success = 0;
            foreach (var spec in AllSpecs)
            {
                if (CaptureCameraCreative(cam, spec))
                {
                    success++;
                }
            }
            EditorUtility.DisplayDialog("Portal Creatives Generated", $"Successfully captured {success}/{AllSpecs.Count} portal creatives according to official guidelines!", "OK");
        }

        public static void OpenCreativesDirectory()
        {
            string root = Path.Combine(Application.dataPath, "PlatformSDK", "PortalCreatives");
            if (!Directory.Exists(root)) EnsureDirectories();
            EditorUtility.RevealInFinder(root);
        }
    }
}
