using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.Universal;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// The URP setup, in code: a desktop and a mobile pipeline asset (the Mobile quality level gets the mobile one),
    /// a renderer without URP's film-grain textures, the post-processing profile (bloom, neutral tonemapping, colour
    /// grading, vignette) and the conversion of the Pocket Sniper art (built-in shaders) to URP shaders.
    /// Menu Cannon City/Set Up URP, or headless with -executeMethod CannonCity.EditorTools.UrpSetup.Apply
    /// </summary>
    public static class UrpSetup
    {
        private const string Dir = "Assets/CannonCity/Rendering";
        public const string ProfilePath = Dir + "/PostFX.asset";
        private const string DefaultPostProcessPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

        [MenuItem("Cannon City/Set Up URP (pipeline, post-processing, materials)", false, 1)]
        public static void Apply()
        {
            Directory.CreateDirectory(Dir);
            PostProcessData lean = LeanPostProcessData();
            UniversalRenderPipelineAsset pc = PipelineAsset("PC", lean, true);
            UniversalRenderPipelineAsset mobile = PipelineAsset("Mobile", lean, false);
            GraphicsSettings.defaultRenderPipeline = pc;
            int current = QualitySettings.GetQualityLevel();
            string[] names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = names[i].Contains("Mobile") ? mobile : pc;
            }
            QualitySettings.SetQualityLevel(current, false);
            AssetDatabase.SaveAssets();

            PostProfile();
            ConvertMaterials();
            AssetDatabase.SaveAssets();
            Debug.Log("[CannonCity] URP set up: PC and Mobile pipeline assets, post-processing profile, materials converted");
        }

        /// <summary>
        /// URP's default post-process data carries ten 512 px film grain noise textures (2.5 MB, barely compressible)
        /// that ship in every build whether or not a Volume uses film grain. Both renderers get a copy without them.
        /// Keep Film Grain intensity at 0 in every Volume.
        /// </summary>
        private static PostProcessData LeanPostProcessData()
        {
            string path = Dir + "/CannonPostProcessData.asset";
            PostProcessData data = AssetDatabase.LoadAssetAtPath<PostProcessData>(path);
            if (data == null)
            {
                PostProcessData source = AssetDatabase.LoadAssetAtPath<PostProcessData>(DefaultPostProcessPath);
                data = ScriptableObject.CreateInstance<PostProcessData>();
                if (source != null) EditorUtility.CopySerialized(source, data);
                AssetDatabase.CreateAsset(data, path);
            }
            // An empty array, not null: URP refills null resource fields from its defaults in the editor
            if (data.textures != null)
            {
                data.textures.filmGrainTex = new Texture2D[0];
                EditorUtility.SetDirty(data);
            }
            return data;
        }

        private static UniversalRenderPipelineAsset PipelineAsset(string name, PostProcessData post, bool desktop)
        {
            string rendererPath = $"{Dir}/{name}_Renderer.asset", assetPath = $"{Dir}/{name}_RPAsset.asset";
            UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }
            renderer.postProcessData = post;
            EditorUtility.SetDirty(renderer);

            UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            SerializedObject so = new SerializedObject(asset);
            Set(so, "m_RequireDepthTexture", false);
            Set(so, "m_RequireOpaqueTexture", false);
            Set(so, "m_SupportsTerrainHoles", false);
            Set(so, "m_SupportsHDR", desktop);
            Set(so, "m_MSAA", desktop ? 4 : 1);
            Set(so, "m_RenderScale", 1f);
            Set(so, "m_MainLightShadowsSupported", true);
            Set(so, "m_MainLightShadowmapResolution", desktop ? 2048 : 1024);
            Set(so, "m_AdditionalLightsRenderingMode", 0); // the sun is the only light
            Set(so, "m_AdditionalLightShadowsSupported", false);
            Set(so, "m_ShadowDistance", desktop ? 95f : 60f);
            Set(so, "m_ShadowCascadeCount", desktop ? 2 : 1);
            Set(so, "m_SoftShadowsSupported", desktop);
            Set(so, "m_UseSRPBatcher", true);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void Set(SerializedObject so, string property, object value)
        {
            SerializedProperty p = so.FindProperty(property);
            if (p == null)
            {
                Debug.LogWarning("[CannonCity] URP asset has no " + property);
                return;
            }
            switch (value)
            {
                case bool b: p.boolValue = b; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
            }
        }

        /// <summary>
        /// The look: sunny and saturated like the reference art. Soft bloom on bright and emissive things, neutral
        /// tonemapping lifted by exposure, plenty of extra colour, a warm white balance and only a hint of vignette.
        /// Also run by Build City Kit (every batch build), so changes here reach every build.
        /// </summary>
        public static void PostProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            foreach (VolumeComponent c in profile.components.ToArray())
            {
                profile.Remove(c.GetType());
                Object.DestroyImmediate(c, true);
            }
            Bloom bloom = Add<Bloom>(profile);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.6f);
            Tonemapping tonemapping = Add<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.Neutral);
            ColorAdjustments color = Add<ColorAdjustments>(profile);
            color.postExposure.Override(0.3f);
            color.contrast.Override(14f);
            color.saturation.Override(32f);
            WhiteBalance balance = Add<WhiteBalance>(profile);
            balance.temperature.Override(6f);
            Vignette vignette = Add<Vignette>(profile);
            vignette.intensity.Override(0.12f);
            vignette.smoothness.Override(0.5f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        /// <summary>
        /// URP's own converter takes Standard, Legacy Diffuse and Mobile materials. The Epic Toon FX legacy particle
        /// shaders it skips are moved to URP Particles/Unlit here. Models whose materials are embedded (towers,
        /// barrel) are reimported so their materials are made with URP's Lit shader.
        /// </summary>
        private static void ConvertMaterials()
        {
            Converters.RunInBatchMode(ConverterContainerId.BuiltInToURP, new List<ConverterId> { ConverterId.Material }, ConverterFilter.Inclusive);

            Shader particles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            int converted = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/ThirdParty" }))
            {
                Material m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m == null || m.shader == null) continue;
                string s = m.shader.name;
                if (!s.StartsWith("Legacy Shaders/Particles/") && !s.StartsWith("Mobile/Particles/") && !s.StartsWith("Particles/")) continue;
                if (s.Contains("VertexLit")) continue;
                bool additive = s.Contains("Additive");
                bool premultiply = s.Contains("Premultiply");
                Texture tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Vector2 scale = m.HasProperty("_MainTex") ? m.GetTextureScale("_MainTex") : Vector2.one;
                Vector2 offset = m.HasProperty("_MainTex") ? m.GetTextureOffset("_MainTex") : Vector2.zero;
                // Legacy particles double their tint
                Color tint = m.HasProperty("_TintColor") ? m.GetColor("_TintColor") * 2f : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                m.shader = particles;
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", scale);
                m.SetTextureOffset("_BaseMap", offset);
                m.SetColor("_BaseColor", tint);
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", additive ? (float)BaseShaderGUI.BlendMode.Additive : premultiply ? (float)BaseShaderGUI.BlendMode.Premultiply : (float)BaseShaderGUI.BlendMode.Alpha);
                BaseShaderGUI.SetMaterialKeywords(m, null, ParticleGUI.SetMaterialKeywords);
                EditorUtility.SetDirty(m);
                converted++;
            }
            Debug.Log($"[CannonCity] Converted {converted} legacy particle materials to URP Particles/Unlit");

            foreach (string folder in new[] { "Assets/ThirdParty/Buildings", "Assets/ThirdParty/models/New folder" })
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
                    AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
        }
    }
}
