using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// Bakes Russo One into a TextMeshPro SDF font asset under Resources, so the HUD loads crisp text without
    /// converting the font at runtime. The asset stays dynamic: glyphs not baked here are still added on demand.
    /// </summary>
    public static class RushFontAssetBuilder
    {
        private const string SourcePath = "Assets/CannonCity/Resources/FoxUI/Fonts/RussoOne-Regular.ttf";
        private const string AssetPath = "Assets/CannonCity/Resources/FoxUI/Fonts/RussoOne SDF.asset";

        private const string BakedCharacters =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~·•×";

        [MenuItem("Cannon City/Bake UI Font (Russo One SDF)", false, 75)]
        public static void BakeFromMenu()
        {
            Bake(true);
        }

        /// <summary>Creates the font asset when it is missing (or always, when <paramref name="force"/> is set).</summary>
        public static TMP_FontAsset Bake(bool force)
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath);
            if (existing != null && !force) return existing;

            Font source = AssetDatabase.LoadAssetAtPath<Font>(SourcePath);
            if (source == null)
            {
                Debug.LogWarning("[CannonCity] Russo One not found at " + SourcePath);
                return null;
            }

            if (existing != null) AssetDatabase.DeleteAsset(AssetPath);

            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            font.name = "RussoOne SDF";
            AssetDatabase.CreateAsset(font, AssetPath);

            // Atlas texture and material live inside the font asset
            font.atlasTextures[0].name = "RussoOne SDF Atlas";
            font.material.name = "RussoOne SDF Material";
            AssetDatabase.AddObjectToAsset(font.atlasTextures[0], font);
            AssetDatabase.AddObjectToAsset(font.material, font);

            font.TryAddCharacters(BakedCharacters, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.Log("[CannonCity] Russo One has no glyph for: " + missing);

            // TMP's default font covers anything Russo One lacks
            if (TMP_Settings.defaultFontAsset != null && TMP_Settings.defaultFontAsset != font)
            {
                font.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };
            }

            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(AssetPath);
            Debug.Log("[CannonCity] Baked UI font to " + AssetPath);
            return font;
        }
    }
}
