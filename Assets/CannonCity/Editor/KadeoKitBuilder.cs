using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// Kadeo as a fighter body (session 10, owner: "yes try kadeo"): the owner's own character from Fun-Factory
    /// (D:\Fun-Factory\Assets\Character\Kadeo, read only, copied into Characters/Kadeo with its metas), made into one
    /// prefab for <see cref="FighterKit.kadeoModel"/>. Fun-Factory draws him with eight skinned meshes and four
    /// materials; here he is one skinned mesh with three submeshes: the outfit (body, head, goggles, wrench, and the
    /// hair, whose colour ramp is painted into a free corner of the outfit atlas), the face (eyes, brows and mouth at
    /// the resting expression, cut out of the 2048 face sheet into a small texture and alpha-clipped) and a copy of the
    /// outfit's triangles for the fighter's ink outline (so the face quads get none). Three draw calls a fighter, like
    /// the fat guy. The outfit atlas is halved to 512 and gets a region map (R sweater, G trousers, B skin, A hair) for
    /// recolouring each fighter in the toon shader (ToonLit _REGIONS): an island of the UV layout belongs to the
    /// region whose colour most of it has, and inside it only that colour family is recoloured, so stripes, seams and
    /// details keep theirs. Called by <see cref="FighterKitBuilder.Build"/>; skipped when neither the copy nor the
    /// Fun-Factory source exists.
    /// </summary>
    public static class KadeoKitBuilder
    {
        public const string SourceDir = "D:/Fun-Factory/Assets/Character/Kadeo/";
        public const string Dir = "Assets/CannonCity/Characters/Kadeo/";
        public const string GenDir = "Assets/CannonCity/Generated/Kadeo/";
        private const string Fbx = Dir + "Kadeo.fbx";
        private const string Outfit = Dir + "Kadeo_Outfit_Main.png", Face = Dir + "Kadeo_Face.png", Hair = Dir + "Kadeo_Hair.png";
        private static readonly string[] Files = { "Kadeo.fbx", "Kadeo_Outfit_Main.png", "Kadeo_Face.png", "Kadeo_Hair.png" };
        /// <summary>Texture sizes in the build: the outfit atlas and its region map (the face is cut to what it shows).</summary>
        private const int AtlasSize = 512;

        private enum Region { None = -1, Top = 0, Pants = 1, Skin = 2, Hair = 3 }

        public static void Build(FighterKit kit, StringBuilder log)
        {
            if (!Copy(log)) return;
            Import();
            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Avatar>().FirstOrDefault();
            if (src == null || avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                log.Append(" Kadeo: no valid humanoid avatar in " + Fbx + ".");
                return;
            }
            Directory.CreateDirectory(GenDir);

            GameObject go = Object.Instantiate(src);
            go.name = "Kadeo";
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            try
            {
                Animator anim = go.GetComponent<Animator>();
                Transform hips = anim != null ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
                SkinnedMeshRenderer[] parts = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (anim == null || hips == null || parts.Length == 0)
                {
                    log.Append(" Kadeo: no animator, hips or meshes.");
                    return;
                }

                Texture2D atlas = LoadPng(Outfit), sheet = LoadPng(Face), ramp = LoadPng(Hair);
                Color32[] atlasPx = atlas.GetPixels32();
                int aw = atlas.width, ah = atlas.height;
                RectInt hairRect = PaintRamp(atlasPx, aw, ah, ramp);

                // Face parts: each one's UV rectangle on the sheet, packed at half size into a small texture
                var faceParts = parts.Where(IsFace).ToList();
                var faceRects = new Dictionary<SkinnedMeshRenderer, RectInt>();
                foreach (SkinnedMeshRenderer p in faceParts) faceRects[p] = UvRect(p.sharedMesh.uv, sheet.width, sheet.height, 4);
                Dictionary<SkinnedMeshRenderer, RectInt> placed = Pack(faceParts, faceRects, 2, out Vector2Int faceSize);
                Texture2D faceTex = FaceTexture(sheet, faceParts, faceRects, placed, faceSize);

                // One mesh: every part moved into the root's space, its bones mapped to one list (a bone appears twice
                // only if two parts were bound to it differently)
                var bones = new List<Transform>();
                var binds = new List<Matrix4x4>();
                var verts = new List<Vector3>();
                var norms = new List<Vector3>();
                var uvs = new List<Vector2>();
                var weights = new List<BoneWeight>();
                var outfitTris = new List<int>();
                var faceTris = new List<int>();
                var outfitVertexFrom = new List<int>(); // first merged vertex of each outfit part, for the islands
                Transform root = go.transform;
                StringBuilder partsLog = new StringBuilder();
                foreach (SkinnedMeshRenderer smr in parts)
                {
                    Mesh m = smr.sharedMesh;
                    if (m == null) continue;
                    bool face = IsFace(smr), hair = IsHair(smr);
                    Matrix4x4 toRoot = root.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                    Matrix4x4 rootToPart = smr.transform.worldToLocalMatrix * root.localToWorldMatrix;
                    Transform[] pb = smr.bones;
                    Matrix4x4[] bp = m.bindposes;
                    int[] map = new int[pb.Length];
                    for (int b = 0; b < pb.Length; b++)
                        map[b] = Slot(bones, binds, pb[b] != null ? pb[b] : hips, b < bp.Length ? bp[b] * rootToPart : Matrix4x4.identity);
                    int rigid = Slot(bones, binds, smr.rootBone != null ? smr.rootBone : hips,
                        (smr.rootBone != null ? smr.rootBone : hips).worldToLocalMatrix * root.localToWorldMatrix);

                    Vector3[] v = m.vertices;
                    Vector3[] n = m.normals;
                    Vector2[] uv = m.uv;
                    BoneWeight[] w = m.boneWeights;
                    int start = verts.Count;
                    if (!face) outfitVertexFrom.Add(start);
                    RectInt from = face ? faceRects[smr] : default, to = face ? placed[smr] : default;
                    for (int i = 0; i < v.Length; i++)
                    {
                        verts.Add(toRoot.MultiplyPoint3x4(v[i]));
                        norms.Add(n.Length == v.Length ? toRoot.MultiplyVector(n[i]).normalized : Vector3.up);
                        Vector2 t = uv.Length == v.Length ? uv[i] : Vector2.zero;
                        if (face)
                        {
                            Vector2 px = new Vector2(t.x * sheet.width - from.x, t.y * sheet.height - from.y) * ((float)to.width / from.width);
                            t = new Vector2((to.x + px.x) / faceSize.x, (to.y + px.y) / faceSize.y);
                        }
                        else if (hair)
                            t = new Vector2((hairRect.x + Mathf.Clamp01(t.x) * hairRect.width) / aw, (hairRect.y + Mathf.Clamp01(t.y) * hairRect.height) / ah);
                        uvs.Add(t);
                        weights.Add(w.Length == v.Length ? Remap(w[i], map) : new BoneWeight { boneIndex0 = rigid, weight0 = 1f });
                    }
                    List<int> into = face ? faceTris : outfitTris;
                    for (int s = 0; s < m.subMeshCount; s++)
                        foreach (int idx in m.GetTriangles(s)) into.Add(start + idx);
                    partsLog.Append($" {smr.name} {m.triangles.Length / 3}");
                }

                Mesh mesh = new Mesh { name = "KadeoBody" };
                mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.boneWeights = weights.ToArray();
                mesh.bindposes = binds.ToArray();
                mesh.subMeshCount = 3;
                mesh.SetTriangles(outfitTris, 0);
                mesh.SetTriangles(faceTris, 1);
                // The ink outline's hull: the outfit again (the fighter's extra material draws the last submesh)
                mesh.SetTriangles(outfitTris, 2);
                mesh.RecalculateBounds();
                Bounds rest = mesh.bounds;
                // Written over the old mesh asset when there is one, so the prefab's reference to it survives a rebuild
                string meshPath = GenDir + "KadeoBody.asset";
                Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(mesh, existing);
                    Object.DestroyImmediate(mesh);
                    mesh = existing;
                    EditorUtility.SetDirty(mesh);
                }
                else AssetDatabase.CreateAsset(mesh, meshPath);

                // The outfit atlas's regions, then both at the build size
                Color32[] regions = Regions(atlasPx, aw, ah, uvs, outfitTris, hairRect, out Vector4 lum, out string regionLog);
                Texture2D outfitTex = SavePng(Downscale(atlasPx, aw, ah, aw / AtlasSize), AtlasSize, AtlasSize, GenDir + "KadeoOutfit.png", true, false);
                Texture2D regionTex = SavePng(Downscale(regions, aw, ah, aw / AtlasSize), AtlasSize, AtlasSize, GenDir + "KadeoRegions.png", false, false);
                Material outfitMat = OutfitMaterial(outfitTex, regionTex, lum);
                Material faceMat = FaceMaterial(faceTex);

                // The prefab: the rig and its animator, the eight parts replaced by the one body
                foreach (SkinnedMeshRenderer smr in parts)
                {
                    if (smr.transform.childCount == 0 && smr.transform != root) Object.DestroyImmediate(smr.gameObject);
                    else Object.DestroyImmediate(smr);
                }
                GameObject bodyGo = new GameObject("Kadeo_Body");
                bodyGo.transform.SetParent(root, false);
                SkinnedMeshRenderer body = bodyGo.AddComponent<SkinnedMeshRenderer>();
                body.sharedMesh = mesh;
                body.bones = bones.ToArray();
                body.rootBone = hips;
                body.sharedMaterials = new[] { outfitMat, faceMat };
                Bounds local = new Bounds(hips.InverseTransformPoint(root.TransformPoint(rest.center)), Vector3.zero);
                foreach (Vector3 c in Corners(rest)) local.Encapsulate(hips.InverseTransformPoint(root.TransformPoint(c)));
                local.Expand(0.4f);
                body.localBounds = local;
                anim.applyRootMotion = false;
                string prefabPath = GenDir + "Kadeo.prefab";
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);

                kit.kadeoModel = prefab;
                kit.kadeoScale = 1.8f / Mathf.Max(0.1f, rest.size.y);
                log.Append($" Kadeo: {verts.Count} vertices, {outfitTris.Count / 3} outfit + {faceTris.Count / 3} face triangles, {bones.Count} bones, " +
                           $"{rest.size.y:0.00} m tall (scale {kit.kadeoScale:0.00}), face texture {faceSize.x}x{faceSize.y}, parts:{partsLog}; {regionLog}.");
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(sheet);
                Object.DestroyImmediate(ramp);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ------------------------------------------------------------------ files

        /// <summary>Copies the files (and their metas, whose GUIDs nothing here uses) from Fun-Factory once.</summary>
        private static bool Copy(StringBuilder log)
        {
            Directory.CreateDirectory(Dir);
            bool copied = false;
            foreach (string f in Files)
            {
                string to = Dir + f;
                if (File.Exists(to)) continue;
                string from = SourceDir + f;
                if (!File.Exists(from))
                {
                    log.Append(" Kadeo: " + f + " is neither here nor in " + SourceDir + ".");
                    return false;
                }
                File.Copy(from, to);
                if (File.Exists(from + ".meta")) File.Copy(from + ".meta", to + ".meta");
                copied = true;
            }
            if (copied) AssetDatabase.Refresh();
            return true;
        }

        /// <summary>Humanoid with the avatar made from the file, mesh data readable (the merge reads it), no materials, clips or blend shapes.</summary>
        private static void Import()
        {
            if (!(AssetImporter.GetAtPath(Fbx) is ModelImporter mi)) return;
            bool dirty = false;
            if (mi.animationType != ModelImporterAnimationType.Human) { mi.animationType = ModelImporterAnimationType.Human; dirty = true; }
            if (mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel) { mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; dirty = true; }
            if (!mi.isReadable) { mi.isReadable = true; dirty = true; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
            if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
            if (mi.importBlendShapes) { mi.importBlendShapes = false; dirty = true; }
            if (mi.importCameras || mi.importLights) { mi.importCameras = false; mi.importLights = false; dirty = true; }
            if (dirty) mi.SaveAndReimport();
        }

        private static bool IsFace(SkinnedMeshRenderer r) => r.name.EndsWith("_Eyes") || r.name.EndsWith("_Brows") || r.name.EndsWith("_Mouth");
        private static bool IsHair(SkinnedMeshRenderer r) => r.name.Contains("Hair");

        private static Texture2D LoadPng(string path)
        {
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        private static Texture2D SavePng(Color32[] px, int w, int h, string path, bool srgb, bool alphaClip)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels32(px);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = srgb;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = Mathf.Max(w, h);
                ti.alphaIsTransparency = alphaClip;
                ti.mipMapsPreserveCoverage = alphaClip;
                ti.alphaTestReferenceValue = 0.5f;
                // The region map's channels are independent weights, and the face's alpha is cut at 0.5: no block compression
                ti.textureCompression = srgb && !alphaClip ? TextureImporterCompression.Compressed : TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Color32[] Downscale(Color32[] px, int w, int h, int k)
        {
            if (k <= 1) return px;
            int ow = w / k, oh = h / k;
            var o = new Color32[ow * oh];
            for (int y = 0; y < oh; y++)
            for (int x = 0; x < ow; x++)
            {
                int r = 0, g = 0, b = 0, a = 0;
                for (int j = 0; j < k; j++)
                for (int i = 0; i < k; i++)
                {
                    Color32 c = px[(y * k + j) * w + x * k + i];
                    r += c.r; g += c.g; b += c.b; a += c.a;
                }
                int n = k * k;
                o[y * ow + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), (byte)(a / n));
            }
            return o;
        }

        // ------------------------------------------------------------------ mesh

        private static int Slot(List<Transform> bones, List<Matrix4x4> binds, Transform t, Matrix4x4 bind)
        {
            for (int i = 0; i < bones.Count; i++)
            {
                if (bones[i] != t) continue;
                bool same = true;
                for (int k = 0; k < 16 && same; k++) same = Mathf.Abs(binds[i][k] - bind[k]) < 1e-3f;
                if (same) return i;
            }
            bones.Add(t);
            binds.Add(bind);
            return bones.Count - 1;
        }

        private static BoneWeight Remap(BoneWeight w, int[] map)
        {
            int M(int i) => i >= 0 && i < map.Length ? map[i] : 0;
            w.boneIndex0 = M(w.boneIndex0);
            w.boneIndex1 = M(w.boneIndex1);
            w.boneIndex2 = M(w.boneIndex2);
            w.boneIndex3 = M(w.boneIndex3);
            return w;
        }

        private static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        }

        // ------------------------------------------------------------------ face

        /// <summary>The texels a mesh's UVs cover on a <paramref name="w"/> x <paramref name="h"/> sheet, with a margin.</summary>
        private static RectInt UvRect(Vector2[] uv, int w, int h, int pad)
        {
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (Vector2 t in uv)
            {
                min = Vector2.Min(min, t);
                max = Vector2.Max(max, t);
            }
            int x0 = Mathf.Clamp(Mathf.FloorToInt(min.x * w) - pad, 0, w - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(min.y * h) - pad, 0, h - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(max.x * w) + pad, x0 + 2, w), y1 = Mathf.Clamp(Mathf.CeilToInt(max.y * h) + pad, y0 + 2, h);
            // Even sizes, so halving lands on whole texels
            int ww = (x1 - x0 + 1) & ~1, hh = (y1 - y0 + 1) & ~1;
            if (x0 + ww > w) x0 = w - ww;
            if (y0 + hh > h) y0 = h - hh;
            return new RectInt(x0, y0, ww, hh);
        }

        /// <summary>Shelf-packs the rectangles at 1/<paramref name="k"/> size into a power-of-two texture.</summary>
        private static Dictionary<SkinnedMeshRenderer, RectInt> Pack(List<SkinnedMeshRenderer> parts, Dictionary<SkinnedMeshRenderer, RectInt> rects, int k, out Vector2Int size)
        {
            var placed = new Dictionary<SkinnedMeshRenderer, RectInt>();
            int width = 1;
            foreach (SkinnedMeshRenderer p in parts) width = Mathf.Max(width, rects[p].width / k);
            width = Mathf.NextPowerOfTwo(Mathf.Max(width, 256));
            int x = 0, y = 0, shelf = 0;
            foreach (SkinnedMeshRenderer p in parts.OrderByDescending(p => rects[p].height))
            {
                int w = rects[p].width / k, h = rects[p].height / k;
                if (x + w > width)
                {
                    x = 0;
                    y += shelf + 2;
                    shelf = 0;
                }
                placed[p] = new RectInt(x, y, w, h);
                x += w + 2;
                shelf = Mathf.Max(shelf, h);
            }
            size = new Vector2Int(width, Mathf.NextPowerOfTwo(Mathf.Max(4, y + shelf)));
            return placed;
        }

        private static Texture2D FaceTexture(Texture2D sheet, List<SkinnedMeshRenderer> parts, Dictionary<SkinnedMeshRenderer, RectInt> from, Dictionary<SkinnedMeshRenderer, RectInt> to, Vector2Int size)
        {
            Color32[] src = sheet.GetPixels32();
            var px = new Color32[size.x * size.y];
            foreach (SkinnedMeshRenderer p in parts)
            {
                RectInt f = from[p], t = to[p];
                int k = Mathf.Max(1, f.width / Mathf.Max(1, t.width));
                for (int y = 0; y < t.height; y++)
                for (int x = 0; x < t.width; x++)
                {
                    int r = 0, g = 0, b = 0, a = 0, n = 0;
                    for (int j = 0; j < k; j++)
                    for (int i = 0; i < k; i++)
                    {
                        int sx = f.x + x * k + i, sy = f.y + y * k + j;
                        if (sx >= sheet.width || sy >= sheet.height) continue;
                        Color32 c = src[sy * sheet.width + sx];
                        r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                        n++;
                    }
                    if (n == 0) continue;
                    // Colours weighted by alpha, so the cut-out edge does not go dark
                    px[(t.y + y) * size.x + t.x + x] = a > 0
                        ? new Color32((byte)(r / a), (byte)(g / a), (byte)(b / a), (byte)(a / n))
                        : new Color32(0, 0, 0, 0);
                }
            }
            return SavePng(px, size.x, size.y, GenDir + "KadeoFace.png", true, true);
        }

        // ------------------------------------------------------------------ outfit atlas

        /// <summary>Paints the hair's colour ramp into a black, unused corner of the atlas; returns where (texels).</summary>
        private static RectInt PaintRamp(Color32[] px, int w, int h, Texture2D ramp)
        {
            int rw = w / 8, rh = h / 64, pad = w / 64;
            RectInt spot = new RectInt(w - rw - pad, pad, rw, rh);
            bool found = false;
            for (int y = h - rh - 2 * pad; y >= 0 && !found; y -= pad)
            for (int x = 0; x + rw + 2 * pad <= w && !found; x += pad)
            {
                if (!Empty(px, w, x, y, rw + 2 * pad, rh + 2 * pad)) continue;
                spot = new RectInt(x + pad, y + pad, rw, rh);
                found = true;
            }
            Color32[] r = ramp.GetPixels32();
            for (int y = 0; y < spot.height; y++)
            for (int x = 0; x < spot.width; x++)
            {
                int sx = Mathf.Min(ramp.width - 1, x * ramp.width / spot.width), sy = Mathf.Min(ramp.height - 1, y * ramp.height / spot.height);
                Color32 c = r[sy * ramp.width + sx];
                c.a = 255;
                px[(spot.y + y) * w + spot.x + x] = c;
            }
            return spot;
        }

        private static bool Empty(Color32[] px, int w, int x0, int y0, int rw, int rh)
        {
            for (int y = y0; y < y0 + rh; y++)
            for (int x = x0; x < x0 + rw; x++)
            {
                Color32 c = px[y * w + x];
                if (c.r > 10 || c.g > 10 || c.b > 10) return false;
            }
            return true;
        }

        /// <summary>
        /// The region map: each UV island of the outfit goes to the region whose colour family most of its texels
        /// have (bright yellow the sweater, the darker olive the trousers, peach the skin), and within it the texels
        /// of that family get weight 1 (dark seams, stripes and details 0). The hair strip is all hair. Also each
        /// region's mean linear luminance, which the shader divides by to keep the painted shading.
        /// </summary>
        private static Color32[] Regions(Color32[] px, int w, int h, List<Vector2> uvs, List<int> tris, RectInt hairRect, out Vector4 lum, out string report)
        {
            int n = uvs.Count;
            // Islands: triangles sharing a vertex (the UV layout splits vertices at seams)
            int[] parent = Enumerable.Range(0, n).ToArray();
            int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            for (int t = 0; t < tris.Count; t += 3)
            {
                int a = Find(tris[t]), b = Find(tris[t + 1]), c = Find(tris[t + 2]);
                parent[b] = a;
                parent[Find(c)] = a;
            }
            // Each island's triangles drawn into a label map (island root + 1), then grown a few texels into the gaps,
            // so bilinear sampling at a seam never reads an unlabelled texel
            int[] label = new int[w * h];
            for (int t = 0; t < tris.Count; t += 3)
            {
                Vector2 a = uvs[tris[t]], b = uvs[tris[t + 1]], c = uvs[tris[t + 2]];
                if (InHair(a, w, h, hairRect)) continue;
                Raster(label, w, h, a, b, c, Find(tris[t]) + 1);
            }
            Grow(label, w, h, 6);

            var counts = new Dictionary<int, int[]>();
            for (int i = 0; i < label.Length; i++)
            {
                if (label[i] == 0) continue;
                Region f = Family(px[i]);
                if (f == Region.None) continue;
                if (!counts.TryGetValue(label[i], out int[] c)) counts[label[i]] = c = new int[3];
                c[(int)f]++;
            }
            var islandRegion = new Dictionary<int, Region>();
            int[] islands = new int[3];
            foreach (KeyValuePair<int, int[]> kv in counts)
            {
                int best = 0;
                for (int r = 1; r < 3; r++)
                    if (kv.Value[r] > kv.Value[best]) best = r;
                if (kv.Value[best] < 40) continue;
                islandRegion[kv.Key] = (Region)best;
                islands[best]++;
            }

            var mask = new Color32[w * h];
            double[] sum = new double[4];
            int[] texels = new int[4];
            for (int i = 0; i < mask.Length; i++)
            {
                int x = i % w, y = i / w;
                Region region = hairRect.Contains(new Vector2Int(x, y)) ? Region.Hair
                    : label[i] != 0 && islandRegion.TryGetValue(label[i], out Region r) ? r : Region.None;
                if (region == Region.None) continue;
                // In a sweater or trousers island the whole yellow family is fabric (the shading reaches into olive)
                Region f = Family(px[i]);
                bool fabric = region == Region.Hair || (region == Region.Skin ? f == Region.Skin : f == Region.Top || f == Region.Pants);
                if (!fabric) continue;
                byte[] m = { 0, 0, 0, 0 };
                m[(int)region] = 255;
                mask[i] = new Color32(m[0], m[1], m[2], m[3]);
                Color lin = ((Color)px[i]).linear;
                sum[(int)region] += 0.2126 * lin.r + 0.7152 * lin.g + 0.0722 * lin.b;
                texels[(int)region]++;
            }
            float Mean(int r) => texels[r] > 0 ? (float)(sum[r] / texels[r]) : 0.5f;
            lum = new Vector4(Mean(0), Mean(1), Mean(2), Mean(3));
            report = $"regions: {islands[0]} sweater, {islands[1]} trouser, {islands[2]} skin islands; texels sweater {texels[0]}, trousers {texels[1]}, " +
                     $"skin {texels[2]}, hair {texels[3]}; mean luminance {lum.x:0.000} {lum.y:0.000} {lum.z:0.000} {lum.w:0.000}; hair strip at {hairRect.x},{hairRect.y}";
            return mask;
        }

        private static bool InHair(Vector2 uv, int w, int h, RectInt r) => r.Contains(new Vector2Int(Mathf.FloorToInt(uv.x * w), Mathf.FloorToInt(uv.y * h)));

        /// <summary>The colour family of a texel: bright yellow (sweater), olive yellow (trousers), peach (skin), or none.</summary>
        private static Region Family(Color32 c)
        {
            Color.RGBToHSV(c, out float hue, out float s, out float v);
            float deg = hue * 360f;
            if (v < 0.28f) return Region.None;
            if (deg >= 30f && deg <= 58f && s > 0.55f) return v > 0.82f ? Region.Top : Region.Pants;
            if (deg >= 10f && deg <= 45f && s >= 0.1f && s <= 0.55f && v > 0.62f) return Region.Skin;
            return Region.None;
        }

        private static void Raster(int[] label, int w, int h, Vector2 a, Vector2 b, Vector2 c, int id)
        {
            Vector2 pa = new Vector2(a.x * w, a.y * h), pb = new Vector2(b.x * w, b.y * h), pc = new Vector2(c.x * w, c.y * h);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.x, Mathf.Min(pb.x, pc.x)))), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x))));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y)))), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y))));
            float area = (pb.x - pa.x) * (pc.y - pa.y) - (pc.x - pa.x) * (pb.y - pa.y);
            if (Mathf.Abs(area) < 1e-6f) return;
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float w0 = ((pb.x - p.x) * (pc.y - p.y) - (pc.x - p.x) * (pb.y - p.y)) / area;
                float w1 = ((pc.x - p.x) * (pa.y - p.y) - (pa.x - p.x) * (pc.y - p.y)) / area;
                float w2 = 1f - w0 - w1;
                if (w0 < -0.02f || w1 < -0.02f || w2 < -0.02f) continue;
                label[y * w + x] = id;
            }
        }

        private static void Grow(int[] label, int w, int h, int steps)
        {
            int[] next = (int[])label.Clone();
            for (int s = 0; s < steps; s++)
            {
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (label[i] != 0) continue;
                    int v = x > 0 && label[i - 1] != 0 ? label[i - 1] : x < w - 1 && label[i + 1] != 0 ? label[i + 1]
                        : y > 0 && label[i - w] != 0 ? label[i - w] : y < h - 1 && label[i + w] != 0 ? label[i + w] : 0;
                    next[i] = v;
                }
                System.Array.Copy(next, label, label.Length);
            }
        }

        // ------------------------------------------------------------------ materials

        private static Material OutfitMaterial(Texture2D outfit, Texture2D regions, Vector4 lum)
        {
            Material m = Mat(GenDir + "KadeoOutfit.mat");
            m.SetTexture("_BaseMap", outfit);
            m.SetTexture("_RegionMap", regions);
            m.SetFloat("_Regions", 1f);
            m.EnableKeyword("_REGIONS");
            m.SetVector("_RegionRef", lum);
            m.SetFloat("_RegionMix", 0f);
            m.SetFloat("_SpecIntensity", 0.25f);
            m.SetFloat("_Rim", 0.3f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material FaceMaterial(Texture2D face)
        {
            Material m = Mat(GenDir + "KadeoFace.mat");
            m.SetTexture("_BaseMap", face);
            m.SetFloat("_AlphaClip", 1f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_Rim", 0f);
            m.SetFloat("_SpecIntensity", 0f);
            // The quads float in front of the head: no shadows from them
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A toon material at <paramref name="path"/>, lit like the fat guy's outfit.</summary>
        private static Material Mat(string path)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("CannonCity/ToonLit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = Shader.Find("CannonCity/ToonLit");
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_Color", Color.white);
            m.SetFloat("_Toon", 1f);
            m.SetFloat("_LitAmbient", 0.7f);
            m.SetColor("_ShadowTint", new Color(0.82f, 0.78f, 0.92f));
            return m;
        }
    }
}
