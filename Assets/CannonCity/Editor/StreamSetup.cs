using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// "Load in pieces" (session 16): the city kits as Addressables groups, so the dressed city streams in after the
    /// first download (ArtStream). Group City holds Streamed/CityKit (address CityKit) and group CityLite the phones'
    /// Streamed/CityKitLite (address CityKitLite); each packs into one bundle with everything its kit references (the
    /// shared Mini City art is in both, so a device downloads one). Local paths: on WebGL "local" bundles are files
    /// in StreamingAssets/aa next to the build, fetched over the network when asked for, and the catalog sits beside
    /// them. Content is built with every player build (the batch builds, the Build System menu), with the bundle
    /// compression of the portal (<see cref="Apply"/>).
    /// Menu Cannon City/Set Up Streaming, or headless -executeMethod CannonCity.EditorTools.StreamSetup.Apply
    /// </summary>
    [InitializeOnLoad]
    public static class StreamSetup
    {
        public const string CityGroup = "City", LiteGroup = "CityLite";

        static StreamSetup()
        {
            // Outside play mode the game's code finds the kit in the project, as it did in Resources
            CityKit.EditorLoad = () => AssetDatabase.LoadAssetAtPath<CityKit>(CityKitBuilder.KitPath);
        }

        [MenuItem("Cannon City/Set Up Streaming (Addressables groups)", false, 31)]
        public static void Apply() => Apply(PlatformType.Poki);

        /// <summary>
        /// Creates or updates the Addressables settings, the two groups and their entries. Poki's bundles are left
        /// uncompressed like the rest of its build (Poki compresses on its CDN); the other portals' are LZ4.
        /// </summary>
        public static AddressableAssetSettings Apply(PlatformType platform)
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            settings.BuildRemoteCatalog = false;
            settings.BuildAddressablesWithPlayerBuild = AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
            BundledAssetGroupSchema.BundleCompressionMode compression = platform == PlatformType.Poki
                ? BundledAssetGroupSchema.BundleCompressionMode.Uncompressed
                : BundledAssetGroupSchema.BundleCompressionMode.LZ4;
            int entries = 0;
            entries += Group(settings, CityGroup, CityKitBuilder.KitPath, ArtStream.CityKey, compression) ? 1 : 0;
            entries += Group(settings, LiteGroup, CityKitBuilder.LiteKitPath, ArtStream.LiteCityKey, compression) ? 1 : 0;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log($"[StreamSetup] Addressables: {entries} of 2 kits addressable, bundles {compression} ({platform})");
            return settings;
        }

        private static bool Group(AddressableAssetSettings settings, string name, string assetPath, string address,
            BundledAssetGroupSchema.BundleCompressionMode compression)
        {
            AddressableAssetGroup group = settings.FindGroup(name)
                ?? settings.CreateGroup(name, false, false, false, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
            BundledAssetGroupSchema schema = group.GetSchema<BundledAssetGroupSchema>() ?? group.AddSchema<BundledAssetGroupSchema>();
            schema.BuildPath.SetVariableByName(settings, AddressableAssetSettings.kLocalBuildPath);
            schema.LoadPath.SetVariableByName(settings, AddressableAssetSettings.kLocalLoadPath);
            schema.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackTogether;
            schema.BundleNaming = BundledAssetGroupSchema.BundleNamingStyle.AppendHash;
            schema.Compression = compression;
            schema.IncludeInBuild = true;
            // The browser keeps the bundle (IndexedDB), so a second visit does not download it again
            schema.UseAssetBundleCache = true;
            EditorUtility.SetDirty(group);

            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            if (string.IsNullOrEmpty(guid))
            {
                Debug.LogWarning($"[StreamSetup] {assetPath} is missing (Cannon City/Build City Kit makes it): group {name} stays empty");
                return false;
            }
            AddressableAssetEntry entry = settings.CreateOrMoveEntry(guid, group, false, false);
            entry.address = address;
            return true;
        }

        /// <summary>
        /// Headless: both city kits rebuilt, the groups set up, and the bundles built on their own (no player), with
        /// their sizes in the log. -executeMethod CannonCity.EditorTools.StreamSetup.Rebuild
        /// </summary>
        public static void Rebuild()
        {
            CityKitBuilder.Build();
            Apply(PlatformType.Poki);
            AddressableAssetSettings.BuildPlayerContent(out UnityEditor.AddressableAssets.Build.AddressablesPlayerBuildResult result);
            bool ok = string.IsNullOrEmpty(result.Error);
            Debug.Log($"[StreamSetup] Content build {(ok ? "done" : "FAILED: " + result.Error)} in {result.Duration:0} s");
            if (ok) Report(UnityEngine.AddressableAssets.Addressables.BuildPath, "aa built in ");
            if (!ok && Application.isBatchMode) EditorApplication.Exit(1);
        }

        /// <summary>
        /// The streamed files a player build left next to itself (StreamingAssets/aa): their sizes in the log, and false
        /// when the catalog is missing (the game would stay the blockout).
        /// </summary>
        public static bool Report(string buildDir) => Report(Path.Combine(buildDir, "StreamingAssets", "aa"), "next to the build ");

        private static bool Report(string aa, string where)
        {
            if (!Directory.Exists(aa))
            {
                Debug.LogError("[StreamSetup] No streamed content in " + aa);
                return false;
            }
            string buildDir = Path.GetDirectoryName(aa);
            var log = new StringBuilder($"[StreamSetup] Streamed files {where}{aa}:");
            bool catalog = false;
            long total = 0;
            foreach (string file in Directory.GetFiles(aa, "*", SearchOption.AllDirectories))
            {
                long size = new FileInfo(file).Length;
                total += size;
                string name = Path.GetFileName(file);
                catalog |= name.StartsWith("catalog");
                log.Append($"\n  {file.Substring(buildDir.Length + 1).Replace('\\', '/')}  {size / 1_000_000f:0.00} MB");
            }
            log.Append($"\n  total {total / 1_000_000f:0.00} MB, catalog {(catalog ? "found" : "MISSING")}");
            if (catalog) Debug.Log(log.ToString());
            else Debug.LogError(log.ToString());
            return catalog;
        }
    }
}
