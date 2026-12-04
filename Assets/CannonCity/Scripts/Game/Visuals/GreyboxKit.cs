using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Greybox building blocks made in code: one shared cube mesh, toon materials cached by colour, see-through glass,
    /// additive glows and world-space numbers. Cannon City's M1 blockout (Map 1, pickups, the cannons) is built from these.
    /// </summary>
    public static class GreyboxKit
    {
        // Colour code (GDD): green helps, red/orange hurts, cyan deflects, clear/white is free, gold = target only
        public static readonly Color Helps = new Color(0.20f, 0.88f, 0.45f, 1f);
        public static readonly Color Hurts = new Color(1.00f, 0.25f, 0.33f, 1f);
        public static readonly Color Deflects = new Color(0.18f, 0.88f, 1.00f, 1f);
        public static readonly Color TargetGold = new Color(1.00f, 0.78f, 0.24f, 1f);
        public static readonly Color Concrete = new Color(0.66f, 0.69f, 0.76f, 1f);

        private static Mesh _cube, _quad;
        private static Shader _toon, _soft;
        private static readonly Dictionary<Color, Material> _toonCache = new Dictionary<Color, Material>();
        private static readonly Dictionary<Color, Material> _glowCache = new Dictionary<Color, Material>();
        private static Material _glass;

        private static Shader ToonShader => _toon != null ? _toon : (_toon = Shader.Find("CannonCity/ToonLit"));
        private static Shader SoftShader => _soft != null ? _soft : (_soft = Shader.Find("CannonCity/SoftParticle"));

        /// <summary>Unit cube centred on the origin. Every UV is the centre so the soft shader draws it solid.</summary>
        public static Mesh Cube => _cube != null ? _cube : (_cube = BuildCube());

        /// <summary>Unit quad in the XY plane facing -Z, UVs 0..1 (the soft shader's ring and dot shapes need them).</summary>
        public static Mesh Quad => _quad != null ? _quad : (_quad = BuildQuad());

        /// <summary>Destroy in play mode, DestroyImmediate in edit mode (the editor probes build views without playing).</summary>
        public static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        public static Material Toon(Color color, float emission = 0f)
        {
            Color key = new Color(color.r, color.g, color.b, emission);
            if (_toonCache.TryGetValue(key, out Material m) && m != null) return m;
            m = new Material(ToonShader) { name = "Toon " + ColorUtility.ToHtmlStringRGB(color) };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Toon", 1f);
            // Some sky light on lit faces and a light lilac shade: sunny, not gloomy (more sky light turns roads blue)
            m.SetFloat("_LitAmbient", 0.55f);
            m.SetColor("_ShadowTint", new Color(0.80f, 0.78f, 0.90f));
            if (emission > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * emission);
            }
            _toonCache[key] = m;
            return m;
        }

        /// <summary>See-through pane: a flat alpha blend (the cube's centre UVs give the soft shader full alpha).</summary>
        public static Material Glass
        {
            get
            {
                if (_glass != null) return _glass;
                _glass = new Material(SoftShader) { name = "Glass", renderQueue = 3000 };
                _glass.SetColor("_Color", new Color(0.78f, 0.94f, 1f, 0.26f));
                _glass.SetFloat("_Shape", 0f);
                _glass.SetFloat("_Softness", 0.01f);
                _glass.SetFloat("_SrcBlend", 5f);  // SrcAlpha
                _glass.SetFloat("_DstBlend", 10f); // OneMinusSrcAlpha
                return _glass;
            }
        }

        /// <summary>Additive glow for rings and dots on Quad. Shape: 0 soft dot, 1 sparkle, 3 ring, 4 streak.</summary>
        public static Material Glow(Color color, float shape)
        {
            Color key = new Color(color.r, color.g, color.b, shape);
            if (_glowCache.TryGetValue(key, out Material m) && m != null) return m;
            m = new Material(SoftShader) { name = "Glow", renderQueue = 3100 };
            m.SetColor("_Color", color);
            m.SetFloat("_Shape", shape);
            m.SetFloat("_Softness", 0.6f);
            m.SetFloat("_SrcBlend", 5f); // SrcAlpha
            m.SetFloat("_DstBlend", 1f); // One: additive
            _glowCache[key] = m;
            return m;
        }

        /// <summary>
        /// A box under <paramref name="parent"/>, its <paramref name="center"/> and <paramref name="rotation"/> in the
        /// parent's own space. (They were world values until session 11: every caller passes offsets from the parent, so
        /// a part of a moving parent, such as a cannon's pennant, sat far off and swung round the city.)
        /// </summary>
        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(center, rotation);
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Cube;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = material == _glass ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        public static GameObject MeshObject(Transform parent, string name, Mesh mesh, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>A flat glow quad (rings, reticles) facing along `facing`.</summary>
        public static GameObject GlowQuad(Transform parent, string name, Vector3 position, Vector3 facing, float size, Color color, float shape)
        {
            GameObject go = MeshObject(parent, name, Quad, Glow(color, shape));
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing, Vector3.up));
            go.transform.localScale = Vector3.one * size;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static TMP_FontAsset _worldFont;

        /// <summary>The game font (Russo One SDF) for world labels; the UI assembly has its own loader (RushFonts).</summary>
        public static TMP_FontAsset WorldFont => _worldFont != null ? _worldFont : (_worldFont = Resources.Load<TMP_FontAsset>("FoxUI/Fonts/RussoOne SDF"));

        /// <summary>World-space number or label in the game font, readable when looking along `facing`.</summary>
        public static TextMeshPro Label(Transform parent, string text, Vector3 position, Vector3 facing, float size, Color color, Vector2? box = null)
        {
            GameObject go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            // TextMeshPro swaps in a RectTransform, so the pose is set after it is added
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing, Vector3.up));
            tmp.font = WorldFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(20f, 6f);
            tmp.outlineWidth = 0.18f;
            tmp.outlineColor = new Color32(20, 24, 40, 255);
            if (box.HasValue)
            {
                // Shrink to fit the sign it is painted on
                tmp.rectTransform.sizeDelta = box.Value;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = size * 0.3f;
                tmp.fontSizeMax = size;
            }
            return tmp;
        }

        /// <summary>Turns a profile of (radius, length) points around the Z axis into a surface of revolution.</summary>
        private static Mesh LatheZ(IList<Vector2> profile, int sides, string name)
        {
            int rings = profile.Count;
            int cols = sides + 1; // the seam column is duplicated so the UVs wrap cleanly
            var vertices = new Vector3[rings * cols];
            var uvs = new Vector2[vertices.Length];
            float length = Mathf.Max(0.0001f, profile[rings - 1].y - profile[0].y);
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < cols; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                Vector2 pt = profile[r];
                vertices[r * cols + s] = new Vector3(Mathf.Cos(a) * pt.x, Mathf.Sin(a) * pt.x, pt.y);
                uvs[r * cols + s] = new Vector2(s / (float)sides, (pt.y - profile[0].y) / length);
            }
            var triangles = new List<int>((rings - 1) * sides * 6);
            for (int r = 0; r < rings - 1; r++)
            for (int s = 0; s < sides; s++)
            {
                int a = r * cols + s, b = a + 1, c = a + cols, d = c + 1;
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
            var mesh = new Mesh { name = name };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A surface of revolution about Y: profile points are (radius, height), bottom to top.</summary>
        public static Mesh LatheY(string name, IList<Vector2> profile, int sides = 16)
        {
            Mesh m = LatheZ(profile, sides, name);
            // Lathe revolves about Z; turn it upright so the profile's height runs along +Y
            Vector3[] v = m.vertices;
            Vector3[] n = m.normals;
            Quaternion q = Quaternion.Euler(-90f, 0f, 0f);
            for (int i = 0; i < v.Length; i++) { v[i] = q * v[i]; n[i] = q * n[i]; }
            m.vertices = v;
            m.normals = n;
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// A flat shape <paramref name="depth"/> thick, centred on z 0: <paramref name="outline"/> in XY, in order round
        /// the edge, and <paramref name="tris"/> (index triples into it) covering the face. Flat shaded.
        /// </summary>
        public static Mesh Extrude(string name, IList<Vector2> outline, IList<int> tris, float depth)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var t = new List<int>();
            float h = depth * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                int b = v.Count;
                foreach (Vector2 p in outline)
                {
                    v.Add(new Vector3(p.x, p.y, side * h));
                    n.Add(new Vector3(0f, 0f, side));
                }
                foreach (int i in tris) t.Add(b + i);
            }
            // Which way round the outline runs (signed area), so every edge's normal points out, notches included
            float area = 0f;
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 a = outline[i], c = outline[(i + 1) % outline.Count];
                area += a.x * c.y - c.x * a.y;
            }
            float turn = area >= 0f ? 1f : -1f;
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 a = outline[i], c = outline[(i + 1) % outline.Count];
                Vector2 edge = c - a;
                Vector3 normal = new Vector3(edge.y, -edge.x, 0f).normalized * turn;
                int b = v.Count;
                v.Add(new Vector3(a.x, a.y, -h)); v.Add(new Vector3(c.x, c.y, -h));
                v.Add(new Vector3(c.x, c.y, h)); v.Add(new Vector3(a.x, a.y, h));
                for (int k = 0; k < 4; k++) n.Add(normal);
                t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            return Finish(name, v, n, t);
        }

        private static readonly Dictionary<Color, Material> _decalCache = new Dictionary<Color, Material>();
        private static Mesh _torus, _spring, _cushion;

        /// <summary>Alpha-blended soft shape for decals (bullet holes). Shape: 0 soft dot, 3 ring.</summary>
        public static Material Decal(Color color, float shape)
        {
            Color key = new Color(color.r, color.g, color.b, color.a + shape * 10f);
            if (_decalCache.TryGetValue(key, out Material m) && m != null) return m;
            m = new Material(SoftShader) { name = "Decal", renderQueue = 2460 };
            m.SetColor("_Color", color);
            m.SetFloat("_Shape", shape);
            m.SetFloat("_Softness", 0.35f);
            m.SetFloat("_SrcBlend", 5f);
            m.SetFloat("_DstBlend", 10f);
            _decalCache[key] = m;
            return m;
        }

        /// <summary>A bullet hole on a surface: a dark pit inside a scorched ring, a hair off the surface.</summary>
        public static GameObject BulletHole(Transform parent, Vector3 point, Vector3 normal, float size = 0.45f)
        {
            if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
            GameObject root = new GameObject("BulletHole");
            root.transform.SetParent(parent, true);
            Vector3 at = point + normal * 0.03f;
            GameObject ring = MeshObject(root.transform, "Scorch", Quad, Decal(new Color(0.12f, 0.1f, 0.09f, 0.75f), 3f));
            ring.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-normal));
            ring.transform.localScale = Vector3.one * size * 1.6f;
            GameObject pit = MeshObject(root.transform, "Pit", Quad, Decal(new Color(0.03f, 0.03f, 0.03f, 0.95f), 0f));
            pit.transform.SetPositionAndRotation(at + normal * 0.005f, Quaternion.LookRotation(-normal));
            pit.transform.localScale = Vector3.one * size;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return root;
        }

        private static Mesh _sphere;

        /// <summary>Sphere of diameter 1 centred on the origin (poles on Y).</summary>
        public static Mesh Sphere
        {
            get
            {
                if (_sphere != null) return _sphere;
                var p = new List<Vector2>();
                for (int i = 0; i <= 10; i++)
                {
                    float a = Mathf.PI * i / 10f;
                    p.Add(new Vector2(Mathf.Sin(a) * 0.5f, -Mathf.Cos(a) * 0.5f));
                }
                return _sphere = LatheY("Sphere", p, 16);
            }
        }

        /// <summary>Unit torus (ring radius 1, tube 0.12) lying in the XY plane, facing Z: a boost ring.</summary>
        public static Mesh Torus => _torus != null ? _torus : (_torus = BuildTorus(1f, 0.12f, 40, 10));

        /// <summary>A coil spring along +z from 0 to 1 (scale z to set its length), coil radius 0.5, wire 0.07.</summary>
        public static Mesh Spring => _spring != null ? _spring : (_spring = BuildSpring(0.5f, 0.07f, 6f, 120, 8));

        /// <summary>A pillow-like rounded box of unit size, for the corner bumper's cushion.</summary>
        public static Mesh Cushion => _cushion != null ? _cushion : (_cushion = BuildSuperEllipsoid(0.28f, 0.28f, 28, 28));

        private static Mesh BuildTorus(float radius, float tube, int seg, int tubeSeg)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
                for (int j = 0; j <= tubeSeg; j++)
                {
                    float b = j * Mathf.PI * 2f / tubeSeg;
                    Vector3 dir = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(a) * Mathf.Cos(b), Mathf.Sin(b));
                    v.Add(c + dir * tube);
                    n.Add(dir);
                }
            }
            Tube(t, seg, tubeSeg);
            return Finish("Torus", v, n, t);
        }

        private static Mesh BuildSpring(float coilRadius, float wire, float turns, int seg, int tubeSeg)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg;
                float a = u * turns * Mathf.PI * 2f;
                Vector3 c = new Vector3(Mathf.Cos(a) * coilRadius, Mathf.Sin(a) * coilRadius, u);
                Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int j = 0; j <= tubeSeg; j++)
                {
                    float b = j * Mathf.PI * 2f / tubeSeg;
                    Vector3 dir = radial * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    // The wire stays round when the spring is scaled along z, near enough at these proportions
                    v.Add(c + new Vector3(dir.x, dir.y, dir.z * 0.4f) * wire);
                    n.Add(dir);
                }
            }
            Tube(t, seg, tubeSeg);
            return Finish("Spring", v, n, t);
        }

        /// <summary>Superellipsoid of unit size: small exponents give a box with soft, padded edges.</summary>
        private static Mesh BuildSuperEllipsoid(float e1, float e2, int rings, int sides)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= rings; i++)
            {
                float lat = -Mathf.PI / 2f + Mathf.PI * i / rings;
                for (int j = 0; j <= sides; j++)
                {
                    float lon = -Mathf.PI + Mathf.PI * 2f * j / sides;
                    float cl = SignPow(Mathf.Cos(lat), e1), sl = SignPow(Mathf.Sin(lat), e1);
                    v.Add(new Vector3(cl * SignPow(Mathf.Cos(lon), e2), sl, cl * SignPow(Mathf.Sin(lon), e2)) * 0.5f);
                }
            }
            for (int i = 0; i < rings; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int a = i * (sides + 1) + j, b = a + sides + 1;
                    t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }
            Mesh m = new Mesh { name = "Cushion" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            FixOutward(m);
            m.RecalculateBounds();
            return m;
        }

        private static float SignPow(float x, float p) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), p);

        private static void Tube(List<int> t, int seg, int tubeSeg)
        {
            for (int i = 0; i < seg; i++)
            {
                for (int j = 0; j < tubeSeg; j++)
                {
                    int a = i * (tubeSeg + 1) + j, b = a + tubeSeg + 1;
                    t.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                }
            }
        }

        private static Mesh Finish(string name, List<Vector3> v, List<Vector3> n, List<int> t)
        {
            Mesh m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetTriangles(t, 0);
            FixWinding(m);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Makes every triangle of a closed, centred mesh face away from its centre.</summary>
        private static void FixOutward(Mesh m)
        {
            Vector3[] v = m.vertices;
            int[] t = m.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                Vector3 mid = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
                if (Vector3.Dot(face, mid) < 0f) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            }
            m.triangles = t;
            m.RecalculateNormals();
        }

        private static Mesh BuildCube()
        {
            var verts = new List<Vector3>(24);
            var norms = new List<Vector3>(24);
            var tris = new List<int>(36);
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (Vector3 n in dirs)
            {
                Vector3 a = n.y != 0f ? Vector3.right : Vector3.up;
                Vector3 u = Vector3.Cross(n, a);
                Vector3 w = Vector3.Cross(n, u);
                int b = verts.Count;
                verts.Add((n - u - w) * 0.5f);
                verts.Add((n + u - w) * 0.5f);
                verts.Add((n + u + w) * 0.5f);
                verts.Add((n - u + w) * 0.5f);
                for (int i = 0; i < 4; i++) norms.Add(n);
                tris.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
            Mesh m = new Mesh { name = "GreyboxCube" };
            m.SetVertices(verts);
            m.SetNormals(norms);
            var uv = new Vector2[24];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(0.5f, 0.5f);
            m.uv = uv;
            m.SetTriangles(tris, 0);
            FixWinding(m);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Flips any triangle whose winding disagrees with its face normal, so the cube is right either way.</summary>
        private static void FixWinding(Mesh m)
        {
            Vector3[] v = m.vertices;
            Vector3[] n = m.normals;
            int[] t = m.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (Vector3.Dot(face, n[t[i]]) < 0f) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            }
            m.triangles = t;
        }

        private static Mesh BuildQuad()
        {
            Mesh m = new Mesh { name = "GreyboxQuad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            // Front face towards -Z: a camera looking along +Z sees it
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }
    }
}
