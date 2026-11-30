using System.IO;
using UnityEditor;
using UnityEngine;

namespace CannonCity.EditorTools
{
    /// <summary>Opens the game's tuning asset in the Inspector, creating it with the default values the first time.</summary>
    public static class CannonSettingsMenu
    {
        private const string AssetPath = "Assets/CannonCity/Resources/" + CannonSettings.ResourcePath + ".asset";

        [MenuItem("Cannon City/Settings (design switches, audio, portals)", false, 20)]
        public static void SelectSettings()
        {
            Selection.activeObject = GetOrCreate();
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        public static CannonSettings GetOrCreate()
        {
            CannonSettings settings = AssetDatabase.LoadAssetAtPath<CannonSettings>(AssetPath);
            if (settings != null) return settings;
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            settings = ScriptableObject.CreateInstance<CannonSettings>();
            AssetDatabase.CreateAsset(settings, AssetPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[CannonCity] Created " + AssetPath);
            return settings;
        }
    }
}
