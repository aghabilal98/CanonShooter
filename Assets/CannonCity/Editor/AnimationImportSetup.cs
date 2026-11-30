using System.IO;
using UnityEditor;
using UnityEngine;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// Import settings for the humanoid clips that come as FBX files, so they retarget onto any humanoid (the fat
    /// guy, later skins). Run by Project Setup; menu Cannon City/Set Up Animation Imports.
    ///  - Animations/Mixamo (our Mixamo downloads, skeleton only): rig Humanoid with an avatar made from each file,
    ///    cycles loop, no materials.
    ///  - Animations/Invector and Animations/StarterAssets (copied from D:\Fun-Factory with their metas): their clip
    ///    splits and per-clip settings are kept as they came. They copied their avatar from a model we do not have
    ///    (Invector's V-Bot, Starter Assets' Armature), so such files get an avatar made from their own skeleton.
    /// The UFE clips are .anim files (already humanoid muscle clips) and need nothing.
    /// </summary>
    public static class AnimationImportSetup
    {
        public const string MixamoFolder = "Assets/CannonCity/Animations/Mixamo";
        public static readonly string[] BorrowedFolders = { "Assets/CannonCity/Animations/Invector", "Assets/CannonCity/Animations/StarterAssets" };

        [MenuItem("Cannon City/Set Up Animation Imports (Humanoid)", false, 40)]
        public static void Apply()
        {
            int changed = 0, total = 0, invalid = 0;
            foreach (string path in Models(new[] { MixamoFolder }))
            {
                total++;
                if (SetUpMixamo(path)) changed++;
                if (!HasHumanAvatar(path)) invalid++;
            }
            foreach (string path in Models(BorrowedFolders))
            {
                total++;
                if (SetUpBorrowed(path)) changed++;
                if (!HasHumanAvatar(path)) invalid++;
            }
            Debug.Log($"[CannonCity] Animation imports: {total} files, {changed} changed, {invalid} without a valid humanoid avatar");
        }

        private static string[] Models(string[] folders)
        {
            string[] guids = AssetDatabase.FindAssets("t:Model", folders);
            string[] paths = new string[guids.Length];
            for (int i = 0; i < guids.Length; i++) paths[i] = AssetDatabase.GUIDToAssetPath(guids[i]);
            return paths;
        }

        private static bool SetUpMixamo(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) return false;
            bool dirty = MakeHumanoid(importer, true);
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                dirty = true;
            }
            if (!importer.importAnimation)
            {
                importer.importAnimation = true;
                dirty = true;
            }

            // Idles, walks, runs, strafes and turning on the spot are cycles; jumps, 90-degree turns and attacks are not
            string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            bool loop = !file.Contains("90") && (file.Contains("idle") || file.Contains("walk") || file.Contains("run") ||
                                                 file.Contains("strafe") || file.Contains("turn"));
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
            bool clipsDirty = false;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                if (clip.loopTime == loop) continue;
                clip.loopTime = loop;
                clipsDirty = true;
            }
            if (clipsDirty) importer.clipAnimations = clips;
            return Save(importer, dirty || clipsDirty);
        }

        private static bool SetUpBorrowed(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) return false;
            // Keep a copied avatar only while its source is in this project
            bool ownAvatar = importer.avatarSetup != ModelImporterAvatarSetup.CopyFromOther || importer.sourceAvatar == null;
            return Save(importer, MakeHumanoid(importer, ownAvatar));
        }

        private static bool MakeHumanoid(ModelImporter importer, bool ownAvatar)
        {
            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                dirty = true;
            }
            if (ownAvatar && importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                dirty = true;
            }
            return dirty;
        }

        private static bool Save(ModelImporter importer, bool dirty)
        {
            if (dirty) importer.SaveAndReimport();
            return dirty;
        }

        private static bool HasHumanAvatar(string path)
        {
            // A file with a copied avatar holds none of its own; check the one it points at
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            Avatar avatar = importer != null && importer.avatarSetup == ModelImporterAvatarSetup.CopyFromOther
                ? importer.sourceAvatar
                : AssetDatabase.LoadAssetAtPath<Avatar>(path);
            if (avatar != null && avatar.isValid && avatar.isHuman) return true;
            Debug.LogWarning($"[CannonCity] {path} has no valid humanoid avatar");
            return false;
        }
    }
}
