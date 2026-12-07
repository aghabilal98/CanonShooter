using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CannonCity
{
    /// <summary>
    /// The props modelled in Blender for this game (owner, 2026-12-01; Resources/Props, imported without materials by
    /// the editor's PropImportSetup): the cannon, the parachute, the cartoon effect meshes and the city's water
    /// towers, power poles, awnings, fire escapes and solar panels. Every mesh carries one colour role at the end of
    /// its name ("Barrel__Paint"): Paint, PanelA and StripeA take the caller's colour, PanelB and StripeB its second
    /// colour, the rest a toon colour of their own. Pivots and attachment points are named empties (Barrel, Muzzle,
    /// FuseTip, Canopy, Wire0...). Their vertex colours are ambient occlusion baked in Blender (ToonLit's _VertexAO).
    /// A missing file gives null and callers keep what they drew before.
    /// The city's own props (water towers, power poles, awnings, fire escapes, solar panels) are not in Resources since
    /// session 16: they stream with the city kit (Streamed/Props, <see cref="CityKit.props"/>) and only the dressing
    /// uses them, which waits for the kit.
    /// </summary>
    public static class PropKit
    {
        public const string Folder = "Props/";

        private static readonly Dictionary<string, GameObject> _loaded = new Dictionary<string, GameObject>();
        private static readonly Dictionary<Material, Material> _clear = new Dictionary<Material, Material>();
        private static readonly char[] RoleEnd = { '.', ' ', '(' };

        public static GameObject Load(string name)
        {
            if (_loaded.TryGetValue(name, out GameObject go)) return go;
            go = Resources.Load<GameObject>(Folder + name);
            if (go == null && CityKit.Current != null) go = CityKit.Current.Prop(name);
            // A streamed prop asked for before its kit landed is not remembered as missing
            if (go != null) _loaded[name] = go;
            return go;
        }

        public static bool Has(string name) => Load(name) != null;

        /// <summary>A painted copy of a prop under <paramref name="parent"/> (null when the prop is missing).</summary>
        public static GameObject Spawn(string name, Transform parent, Color paint, Color second, bool shadows = true, bool seeThrough = false)
        {
            GameObject prefab = Load(name);
            if (prefab == null) return null;
            GameObject go = Object.Instantiate(prefab, parent, false);
            go.name = name;
            Paint(go, paint, second, shadows, seeThrough);
            return go;
        }

        /// <summary>Gives every mesh under <paramref name="go"/> the toon material of its role.</summary>
        public static void Paint(GameObject go, Color paint, Color second, bool shadows, bool seeThrough)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material m = Occluded(RoleMaterial(Role(r.name), paint, second));
                if (seeThrough) m = Clear(m);
                Material[] mats = r.sharedMaterials;
                if (mats.Length == 0) mats = new Material[1];
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        /// <summary>The colour role at the end of an object's name: "Barrel__Paint.001" is Paint.</summary>
        public static string Role(string objectName)
        {
            int at = objectName.LastIndexOf("__", System.StringComparison.Ordinal);
            if (at < 0) return "";
            string role = objectName.Substring(at + 2);
            int end = role.IndexOfAny(RoleEnd);
            return end >= 0 ? role.Substring(0, end) : role;
        }

        public static Material RoleMaterial(string role, Color paint, Color second)
        {
            switch (role)
            {
                case "Paint":
                case "PanelA":
                case "StripeA": return GreyboxKit.Toon(paint);
                case "PanelB":
                case "StripeB": return GreyboxKit.Toon(second);
                case "Wood": return GreyboxKit.Toon(new Color(0.72f, 0.45f, 0.25f));
                case "Iron": return GreyboxKit.Toon(new Color(0.22f, 0.24f, 0.31f));
                case "Gold": return GreyboxKit.Toon(new Color(1f, 0.78f, 0.24f), 0.35f);
                case "White": return GreyboxKit.Toon(new Color(0.97f, 0.96f, 0.92f));
                case "Dark": return GreyboxKit.Toon(new Color(0.06f, 0.06f, 0.09f));
                case "Lines": return GreyboxKit.Toon(new Color(0.93f, 0.92f, 0.88f));
                case "Smoke": return GreyboxKit.Toon(new Color(0.96f, 0.96f, 0.98f));
                case "Glow": return GreyboxKit.Toon(paint, 2f);
                case "Roof": return GreyboxKit.Toon(new Color(0.45f, 0.3f, 0.25f));
                case "Metal": return GreyboxKit.Toon(new Color(0.66f, 0.7f, 0.74f));
                case "Solar": return GreyboxKit.Toon(new Color(0.16f, 0.26f, 0.58f), 0.15f);
                case "Glass": return GreyboxKit.Toon(new Color(0.70f, 0.88f, 0.98f), 0.2f);
                case "Grass": return GreyboxKit.Toon(new Color(0.40f, 0.74f, 0.36f));
                case "Stone": return GreyboxKit.Toon(new Color(0.84f, 0.82f, 0.78f));
                default: return GreyboxKit.Toon(paint);
            }
        }

        /// <summary>The first mesh in a prop (the effect files hold one each).</summary>
        public static Mesh FirstMesh(string name)
        {
            GameObject prefab = Load(name);
            MeshFilter mf = prefab != null ? prefab.GetComponentInChildren<MeshFilter>(true) : null;
            return mf != null ? mf.sharedMesh : null;
        }

        /// <summary>A child anywhere below <paramref name="root"/> by name (Blender's empties), or null.</summary>
        public static Transform Find(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform t = Find(root.GetChild(i), name);
                if (t != null) return t;
            }
            return null;
        }

        /// <summary>
        /// A copy of a toon material that reads the props' vertex colour as the ambient occlusion baked in Blender
        /// (dark creases, crisp lit faces); a mesh without colours reads as unoccluded.
        /// </summary>
        private static Material Occluded(Material m)
        {
            if (m == null || !m.HasProperty("_VertexAO")) return m;
            if (_occluded.TryGetValue(m, out Material c)) return c;
            c = new Material(m) { name = m.name + " (AO)" };
            c.SetFloat("_VertexAO", 1f);
            _occluded[m] = c;
            return c;
        }

        private static readonly Dictionary<Material, Material> _occluded = new Dictionary<Material, Material>();

        /// <summary>A copy of a toon material that cuts the see-through hole round the followed fighter.</summary>
        private static Material Clear(Material m)
        {
            if (m == null || !m.HasProperty("_SeeThrough")) return m;
            if (_clear.TryGetValue(m, out Material c)) return c;
            c = new Material(m) { name = m.name + " (see-through)" };
            c.SetFloat("_SeeThrough", 1f);
            _clear[m] = c;
            return c;
        }
    }
}
