using UnityEditor;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// Import settings for the props modelled in Blender (Resources/Props, and since session 16 the city props that
    /// stream with the city kit in Streamed/Props; owner 2026-12-01; see PropKit): no
    /// materials (the game paints each mesh by the colour role in its name), no animation or rig, readable meshes
    /// (the city props are static-batched at run time), metres as exported (Blender's FBX export bakes the axes,
    /// front to +Z), and medium mesh compression for the download.
    /// </summary>
    public sealed class PropImportSetup : AssetPostprocessor
    {
        public const string Folder = "Assets/CannonCity/Resources/Props/";
        public const string StreamedFolder = "Assets/CannonCity/Streamed/Props/";

        /// <summary>Where a prop's file is: Resources/Props, or Streamed/Props for the city's own.</summary>
        public static string PathOf(string name)
        {
            string streamed = StreamedFolder + name + ".fbx";
            return System.IO.File.Exists(streamed) ? streamed : Folder + name + ".fbx";
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder) && !assetPath.StartsWith(StreamedFolder)) return;
            ModelImporter m = (ModelImporter)assetImporter;
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.animationType = ModelImporterAnimationType.None;
            m.importAnimation = false;
            m.importBlendShapes = false;
            m.importCameras = false;
            m.importLights = false;
            m.importVisibility = false;
            m.isReadable = true;
            m.addCollider = false;
            m.globalScale = 1f;
            m.useFileScale = true;
            m.bakeAxisConversion = false;
            m.importNormals = ModelImporterNormals.Import;
            m.meshCompression = ModelImporterMeshCompression.Medium;
            m.generateSecondaryUV = false;
        }
    }
}
