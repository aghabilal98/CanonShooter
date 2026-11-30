using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// Fills Resources/UiKit.asset from the hyper-casual GUI art copied out of Pocket Sniper into Assets/ThirdParty:
    /// imports each picked texture as a sprite (with 9-slice borders for pills, popups and bars) and bakes the kit's
    /// Bumpo display font into a TextMeshPro SDF asset. Run by every batch build; menu Cannon City/Build UI Kit.
    /// </summary>
    public static class UiKitBuilder
    {
        public const string KitPath = "Assets/CannonCity/Resources/UiKit.asset";
        private const string Gui = "Assets/ThirdParty/GUI Mobile Hyper-Casual/Sprites/Sprites by Menu/";
        private const string Game = "Assets/ThirdParty/Game 1/Ui/";
        private const string FontSource = "Assets/ThirdParty/GUI Mobile Hyper-Casual/Font/Bumpo.ttf";
        private const string FontAsset = "Assets/CannonCity/Generated/Bumpo SDF.asset";

        private const string BakedCharacters =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~·•×";

        [MenuItem("Cannon City/Build UI Kit", false, 31)]
        public static void Build()
        {
            UiKit kit = AssetDatabase.LoadAssetAtPath<UiKit>(KitPath);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<UiKit>();
                AssetDatabase.CreateAsset(kit, KitPath);
            }

            // Pills: round ends keep their shape however wide the button is
            kit.pillBlue = Sprite(Gui + "Buttons-assets/Button5.png", Pill(152));
            kit.pillYellow = Sprite(Gui + "Buttons-assets/Button6.png", Pill(152));
            kit.pillPurple = Sprite(Gui + "Buttons-assets/Button7.png", Pill(152));
            kit.pillGreen = Sprite(Gui + "Buttons-assets/Button8.png", Pill(152));
            kit.pillSlate = Sprite(Gui + "In Game-assets/Case level.png", Pill(99));
            // Popups: the coloured header bar and the bottom lip stay put, the white body stretches
            Vector4 popup = new Vector4(60, 70, 60, 130);
            kit.popupGreen = Sprite(Gui + "Home-assets/Pop up Green.png", popup);
            kit.popupYellow = Sprite(Gui + "Home-assets/Pop up Yellow.png", popup);
            kit.popupPurple = Sprite(Gui + "Home-assets/Pop up Purple.png", popup);
            kit.winHeader = Sprite(Gui + "Win-assets/Background Win.png", new Vector4(80, 40, 80, 20));
            kit.barBack = Sprite(Gui + "In Game-assets/Background Progress Bar in game.png", Pill(90));
            kit.barFill = Sprite(Gui + "In Game-assets/Bar Progress in game yellow.png", Pill(70));

            kit.nice = Sprite(Game + "LEVEL COM/Nice.png");
            kit.great = Sprite(Game + "LEVEL COM/Gre.png");
            kit.excellent = Sprite(Game + "LEVEL COM/Exce.png");
            kit.awesome = Sprite(Game + "LEVEL COM/Awe.png");
            kit.levelCompleted = Sprite(Gui + "Win-assets/LEVEL  COMPLETED_.png");
            kit.win = Sprite(Gui + "Win-assets/WIN.png");
            kit.tryAgain = Sprite(Game + "LEvel Fail/Try again.png");
            kit.soNear = Sprite(Game + "LEvel Fail/So Near.png");
            kit.almostNear = Sprite(Game + "LEvel Fail/Almost near.png");
            kit.neverGiveUp = Sprite(Game + "LEvel Fail/Never give Up.png");
            kit.radialShine = Sprite(Gui + "Win-assets/Radial Shine Win.png");
            kit.bolt = FirstSprite("Assets/ThirdParty/GUI Mobile Hyper-Casual/Sprites/Items PSD + PNG/Bolt");
            kit.crown = FirstSprite("Assets/ThirdParty/GUI Mobile Hyper-Casual/Sprites/Items PSD + PNG/Crown");
            kit.sadFace = Sprite(Game + "LEvel Fail/SAD  2.png");
            kit.happyFace = Sprite(Game + "LEVEL COM/EM 2.png");
            kit.font = BakeFont();

            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CannonCity] UI kit built (font {(kit.font != null ? "ok" : "MISSING")}, pills {(kit.pillGreen != null ? "ok" : "MISSING")})");
        }

        private static Vector4 Pill(int height) => new Vector4(height / 2, 0, height / 2, 0);

        /// <summary>Imports <paramref name="path"/> as a single sprite with the given border (left, bottom, right, top).</summary>
        private static Sprite Sprite(string path, Vector4 border = default)
        {
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null)
            {
                Debug.LogWarning("[CannonCity] UI kit: missing " + path);
                return null;
            }
            bool dirty = ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single ||
                         ti.spriteBorder != border || ti.mipmapEnabled || ti.maxTextureSize > 1024;
            if (dirty)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spriteBorder = border;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.maxTextureSize = Mathf.Min(ti.maxTextureSize, 1024);
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite FirstSprite(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return null;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.EndsWith(".png")) return Sprite(p);
            }
            return null;
        }

        /// <summary>Bumpo, baked once to a TextMeshPro SDF asset (Russo One stands in for any glyph it lacks).</summary>
        private static TMP_FontAsset BakeFont()
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAsset);
            if (existing != null) return existing;
            Font source = AssetDatabase.LoadAssetAtPath<Font>(FontSource);
            if (source == null)
            {
                Debug.LogWarning("[CannonCity] UI kit: Bumpo not found at " + FontSource);
                return null;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(FontAsset));
            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, 72, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            font.name = "Bumpo SDF";
            AssetDatabase.CreateAsset(font, FontAsset);
            font.atlasTextures[0].name = "Bumpo SDF Atlas";
            font.material.name = "Bumpo SDF Material";
            AssetDatabase.AddObjectToAsset(font.atlasTextures[0], font);
            AssetDatabase.AddObjectToAsset(font.material, font);
            font.TryAddCharacters(BakedCharacters, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.Log("[CannonCity] Bumpo has no glyph for: " + missing);
            TMP_FontAsset russo = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/CannonCity/Resources/FoxUI/Fonts/RussoOne SDF.asset");
            if (russo != null) font.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { russo };
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            return font;
        }
    }
}
