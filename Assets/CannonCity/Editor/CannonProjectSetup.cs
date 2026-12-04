using System;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// Project setup kept in code rather than clicked through Player Settings. Menu Cannon City/Project Setup, or headless:
    /// Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod CannonCity.EditorTools.CannonProjectSetup.ApplyAll
    /// </summary>
    public static class CannonProjectSetup
    {
        public const string MainScenePath = "Assets/CannonCity/Scenes/Main.unity";
        private const string FontPath = "Assets/CannonCity/Resources/FoxUI/Fonts/RussoOne SDF.asset";
        private const string PostProfilePath = "Assets/CannonCity/Rendering/PostFX.asset";

        [MenuItem("Cannon City/Project Setup (player settings, main scene)", false, 0)]
        public static void ApplyAll()
        {
            ApplyPlayerSettings();
            CannonSettingsMenu.GetOrCreate();
            PointTmpAtGameFont();
            EnsureMainScene();
            AnimationImportSetup.Apply();
            FighterKitBuilder.Build();
            StreamSetup.Apply();
            AssetDatabase.SaveAssets();
            Debug.Log("[CannonCity] Project setup applied");
        }

        public static void ApplyPlayerSettings()
        {
            PlayerSettings.productName = "Cannon City";
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;

            // Download size: strip hard (the game assembly is kept whole by link.xml) and compile for size
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.dataCaching = true;
            ApplyWebGLCodeOptimization("DiskSize");
        }

        /// <summary>
        /// Unity 6's WebGL "Code Optimization" build setting (Shorter Build Time / Runtime Speed / Disk Size, with or
        /// without LTO). Set by name through reflection so a different editor version only logs instead of breaking.
        /// It lives in the user's build settings, not in the project, so the batch build applies it again each time.
        /// </summary>
        public static void ApplyWebGLCodeOptimization(string valueName)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType("UnityEditor.WebGL.UserBuildSettings");
                if (type == null) continue;
                PropertyInfo prop = type.GetProperty("codeOptimization", BindingFlags.Public | BindingFlags.Static);
                if (prop == null || !prop.PropertyType.IsEnum || !Enum.IsDefined(prop.PropertyType, valueName))
                {
                    Debug.LogWarning("[CannonCity] WebGL code optimization '" + valueName + "' not available; left as is");
                    return;
                }
                prop.SetValue(null, Enum.Parse(prop.PropertyType, valueName));
                Debug.Log("[CannonCity] WebGL code optimization = " + valueName);
                return;
            }
            Debug.LogWarning("[CannonCity] WebGL build settings not found; code optimization left as is");
        }

        /// <summary>
        /// TMP Settings came from AirFighter (through Ricochet Rush) pointing at LiberationSans and the EmojiOne sprites, which this project
        /// leaves out on purpose (Resources content always ships). Russo One becomes TMP's default font.
        /// </summary>
        public static void PointTmpAtGameFont()
        {
            TMP_Settings settings = Resources.Load<TMP_Settings>("TMP Settings");
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (settings == null || font == null)
            {
                Debug.LogWarning("[CannonCity] TMP Settings or the Russo One font asset is missing; TMP default font not changed");
                return;
            }
            SerializedObject so = new SerializedObject(settings);
            SerializedProperty defaultFont = so.FindProperty("m_defaultFontAsset");
            if (defaultFont != null) defaultFont.objectReferenceValue = font;
            SerializedProperty sprite = so.FindProperty("m_defaultSpriteAsset");
            if (sprite != null) sprite.objectReferenceValue = null;
            SerializedProperty fallbacks = so.FindProperty("m_fallbackFontAssets");
            if (fallbacks != null) fallbacks.ClearArray();
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
        }

        /// <summary>
        /// The one scene: a CannonGame (camera, light, audio, portal, backend) and the HUD. Everything else is built
        /// in code at runtime, so the scene stays tiny and merges cleanly.
        /// </summary>
        public static void EnsureMainScene()
        {
            if (!File.Exists(MainScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MainScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                CannonGame game = new GameObject("CannonGame").AddComponent<CannonGame>();
                game.postProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
                if (game.postProfile == null) Debug.LogWarning("[CannonCity] No post-processing profile at " + PostProfilePath);
                new GameObject("Hud").AddComponent<RushHud>();
                EditorSceneManager.SaveScene(scene, MainScenePath);
                Debug.Log("[CannonCity] Created " + MainScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };
        }
    }
}
