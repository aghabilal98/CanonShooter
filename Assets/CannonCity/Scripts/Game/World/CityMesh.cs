using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CannonCity
{
    /// <summary>Surface kinds of the city shader (CityToon.shader reads them from UV1.x).</summary>
    public enum CityKind { Plain = 0, Wall = 1, Roof = 2, Street = 3, Paving = 4, Grass = 5, Water = 6, Neon = 7, Line = 8 }

    /// <summary>
    /// Collects the city's boxes as vertex-coloured faces in 120 m chunks and builds one mesh per chunk and shadow
    /// setting, all drawn with the one city material: a few dozen renderers for the whole map instead of one per
    /// colour per chunk (M1 had 615, each drawn again for depth and shadows), and no GameObject per box.
    /// Bottom faces are left out (the camera is always above). UV0 is metres across the face, UV1 the kind, the
    /// face's size and the see-through flag (see CityToon.shader).
    /// </summary>
    public sealed class CityMesh
    {
        public const float ChunkSize = 120f;

        [System.Flags]
        public enum Faces
        {
            None = 0, Top = 1, North = 2, South = 4, East = 8, West = 16,
            Sides = North | South | East | West,
            Visible = Top | Sides
        }

        private sealed class Chunk
        {
            public readonly List<Vector3> v = new List<Vector3>(2048);
            public readonly List<Vector3> n = new List<Vector3>(2048);
            public readonly List<Color32> c = new List<Color32>(2048);
            public readonly List<Vector2> uv0 = new List<Vector2>(2048);
            public readonly List<Vector4> uv1 = new List<Vector4>(2048);
            public readonly List<int> t = new List<int>(3072);
            public bool shadows;
        }

        private readonly Dictionary<int, Chunk> _chunks = new Dictionary<int, Chunk>();

        /// <summary>Boxes and meshes added (for the probe).</summary>
        public int Boxes { get; private set; }

        private Chunk ChunkAt(Vector3 centre, bool shadows)
        {
            int cx = Mathf.Clamp(Mathf.FloorToInt((centre.x + 1200f) / ChunkSize), 0, 99);
            int cz = Mathf.Clamp(Mathf.FloorToInt((centre.z + 1200f) / ChunkSize), 0, 99);
            int key = (cx * 100 + cz) * 2 + (shadows ? 1 : 0);
            if (!_chunks.TryGetValue(key, out Chunk k)) _chunks[key] = k = new Chunk { shadows = shadows };
            return k;
        }

        /// <summary>An axis-aligned box: <paramref name="sides"/> on the walls, <paramref name="top"/> on the lid.</summary>
        public void Box(Vector3 min, Vector3 max, Color color, CityKind sides, CityKind top, bool seeThrough, bool shadows = true, Faces faces = Faces.Visible)
        {
            Boxes++;
            Chunk k = ChunkAt((min + max) * 0.5f, shadows);
            Vector3 s = max - min;
            Color32 col = color;
            float st = seeThrough ? 1f : 0f;
            if ((faces & Faces.Top) != 0)
                Quad(k, new Vector3(min.x, max.y, min.z), new Vector3(max.x, max.y, min.z), new Vector3(max.x, max.y, max.z), new Vector3(min.x, max.y, max.z),
                    Vector3.up, new Vector2(s.x, s.z), col, top, st);
            if ((faces & Faces.South) != 0)
                Quad(k, new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z), new Vector3(max.x, max.y, min.z), new Vector3(min.x, max.y, min.z),
                    Vector3.back, new Vector2(s.x, s.y), col, sides, st);
            if ((faces & Faces.North) != 0)
                Quad(k, new Vector3(max.x, min.y, max.z), new Vector3(min.x, min.y, max.z), new Vector3(min.x, max.y, max.z), new Vector3(max.x, max.y, max.z),
                    Vector3.forward, new Vector2(s.x, s.y), col, sides, st);
            if ((faces & Faces.West) != 0)
                Quad(k, new Vector3(min.x, min.y, max.z), new Vector3(min.x, min.y, min.z), new Vector3(min.x, max.y, min.z), new Vector3(min.x, max.y, max.z),
                    Vector3.left, new Vector2(s.z, s.y), col, sides, st);
            if ((faces & Faces.East) != 0)
                Quad(k, new Vector3(max.x, min.y, min.z), new Vector3(max.x, min.y, max.z), new Vector3(max.x, max.y, max.z), new Vector3(max.x, max.y, min.z),
                    Vector3.right, new Vector2(s.z, s.y), col, sides, st);
        }

        /// <summary>A box by its bottom centre and size.</summary>
        public void BoxAt(Vector3 bottomCenter, Vector3 size, Color color, CityKind sides, CityKind top, bool seeThrough, bool shadows = true)
        {
            Vector3 half = new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
            Box(bottomCenter - half, bottomCenter + half + new Vector3(0f, size.y, 0f), color, sides, top, seeThrough, shadows);
        }

        /// <summary>Any mesh (tree tops), placed by <paramref name="m"/>, in one colour and kind.</summary>
        public void AddMesh(Mesh mesh, Matrix4x4 m, Color color, CityKind kind, bool seeThrough, bool shadows = true)
        {
            Boxes++;
            Chunk k = ChunkAt(m.MultiplyPoint3x4(Vector3.zero), shadows);
            Vector3[] verts = mesh.vertices;
            Vector3[] norms = mesh.normals;
            int[] tris = mesh.triangles;
            int start = k.v.Count;
            Color32 col = color;
            // A big face size and a point in its middle: no bevel line anywhere on a rounded shape
            Vector4 u1 = new Vector4((float)kind, 100f, 100f, seeThrough ? 1f : 0f);
            for (int i = 0; i < verts.Length; i++)
            {
                k.v.Add(m.MultiplyPoint3x4(verts[i]));
                k.n.Add(norms.Length == verts.Length ? m.MultiplyVector(norms[i]).normalized : Vector3.up);
                k.c.Add(col);
                k.uv0.Add(new Vector2(50f, 50f));
                k.uv1.Add(u1);
            }
            for (int i = 0; i < tris.Length; i++) k.t.Add(start + tris[i]);
        }

        /// <summary>a, b, c, d: bottom left, bottom right, top right, top left, seen from outside.</summary>
        private static void Quad(Chunk k, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 size, Color32 col, CityKind kind, float st)
        {
            if (size.x <= 0f || size.y <= 0f) return;
            int i = k.v.Count;
            k.v.Add(a); k.v.Add(b); k.v.Add(c); k.v.Add(d);
            Vector4 u1 = new Vector4((float)kind, size.x, size.y, st);
            for (int j = 0; j < 4; j++)
            {
                k.n.Add(n);
                k.c.Add(col);
                k.uv1.Add(u1);
            }
            k.uv0.Add(Vector2.zero);
            k.uv0.Add(new Vector2(size.x, 0f));
            k.uv0.Add(size);
            k.uv0.Add(new Vector2(0f, size.y));
            k.t.Add(i); k.t.Add(i + 3); k.t.Add(i + 2);
            k.t.Add(i); k.t.Add(i + 2); k.t.Add(i + 1);
        }

        /// <summary>Makes the chunk meshes under <paramref name="parent"/>; returns how many renderers that took.</summary>
        public int Build(Transform parent, Material material)
        {
            int count = 0;
            foreach (KeyValuePair<int, Chunk> kv in _chunks)
            {
                Chunk k = kv.Value;
                if (k.v.Count == 0) continue;
                Mesh m = new Mesh
                {
                    name = "City " + kv.Key,
                    indexFormat = k.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
                };
                m.SetVertices(k.v);
                m.SetNormals(k.n);
                m.SetColors(k.c);
                m.SetUVs(0, k.uv0);
                m.SetUVs(1, k.uv1);
                m.SetTriangles(k.t, 0, true);
                m.UploadMeshData(true);
                GameObject go = new GameObject(m.name);
                go.transform.SetParent(parent, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = m;
                MeshRenderer r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = k.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                count++;
            }
            _chunks.Clear();
            return count;
        }
    }
}
