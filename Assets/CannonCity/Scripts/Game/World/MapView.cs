using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Dresses Map 1's layout (MapLayout, from the simulation) as an M1 blockout in the toon look: pastel buildings
    /// with window bands and roof caps, streets with kerbs and lane lines, the named places' props, the harbour, the
    /// pier and its 24 cannons. Everything still is static-batched. Box colliders are added only so ragdolls land on
    /// things; the rules never use them (they have their own collision, MapCollision).
    /// Buildings, canopies, tree tops and containers use see-through materials: the toon shader cuts a dithered hole
    /// round the followed fighter where they stand in the way (GDD: buildings in the way fade).
    /// </summary>
    public sealed class MapView : MonoBehaviour
    {
        private static readonly Color[] BuildingColours =
        {
            new Color(0.98f, 0.80f, 0.62f), new Color(0.72f, 0.86f, 0.98f), new Color(0.98f, 0.70f, 0.70f), new Color(0.78f, 0.93f, 0.75f),
            new Color(1.00f, 0.92f, 0.62f), new Color(0.86f, 0.78f, 0.96f), new Color(0.94f, 0.94f, 0.90f), new Color(0.65f, 0.88f, 0.86f)
        };
        private static readonly Color[] CarColours =
        {
            new Color(0.93f, 0.27f, 0.27f), new Color(0.25f, 0.55f, 0.95f), new Color(1f, 0.82f, 0.2f), new Color(0.95f, 0.95f, 0.95f),
            new Color(0.3f, 0.75f, 0.4f), new Color(0.55f, 0.35f, 0.8f), new Color(0.2f, 0.2f, 0.24f), new Color(1f, 0.55f, 0.2f)
        };
        private static readonly Color[] ContainerColours =
        {
            new Color(0.85f, 0.25f, 0.2f), new Color(0.2f, 0.5f, 0.85f), new Color(0.95f, 0.65f, 0.15f), new Color(0.25f, 0.65f, 0.4f),
            new Color(0.55f, 0.55f, 0.6f), new Color(0.7f, 0.3f, 0.6f)
        };

        private readonly Dictionary<Color, Material> _seeThrough = new Dictionary<Color, Material>();
        private Transform _static;
        private BoxCollider[] _unused;
        private GameObject _colliders;

        public Transform[] CannonBarrels { get; private set; }

        public static MapView Build(MapLayout map, Transform parent)
        {
            GameObject go = new GameObject("Map");
            go.transform.SetParent(parent, false);
            MapView v = go.AddComponent<MapView>();
            v.Create(map);
            return v;
        }

        private Material Toon(Color c) => GreyboxKit.Toon(c);

        private Material SeeThrough(Color c)
        {
            if (_seeThrough.TryGetValue(c, out Material m)) return m;
            m = new Material(GreyboxKit.Toon(c)) { name = "SeeThrough " + ColorUtility.ToHtmlStringRGB(c) };
            m.SetFloat("_SeeThrough", 1f);
            _seeThrough[c] = m;
            return m;
        }

        private GameObject Box(Vector3 min, Vector3 max, Material m, bool shadows = true)
        {
            GameObject b = GreyboxKit.Box(_static, "B", (min + max) * 0.5f, max - min, Quaternion.identity, m);
            if (!shadows) b.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return b;
        }

        private GameObject BoxAt(Vector3 bottomCenter, Vector3 size, Material m, bool shadows = true) =>
            Box(bottomCenter - new Vector3(size.x, 0f, size.z) * 0.5f, bottomCenter + new Vector3(size.x * 0.5f, size.y, size.z * 0.5f), m, shadows);

        private void Create(MapLayout map)
        {
            _static = new GameObject("Static").transform;
            _static.SetParent(transform, false);
            float H = MapLayout.Half;

            // Ground: streets everywhere, then the blocks' own ground on top, kerbs and lane lines
            Box(new Vector3(-H - 60f, -0.5f, -H), new Vector3(H + 60f, 0f, H + 60f), Toon(new Color(0.40f, 0.42f, 0.48f)), false);
            for (int j = 0; j < MapLayout.Blocks; j++)
            for (int i = 0; i < MapLayout.Blocks; i++)
            {
                float x0 = MapLayout.BlockMin(i), z0 = MapLayout.BlockMin(j), s = MapLayout.BlockSize;
                MapPlace place = map.PlaceAt(x0 + s * 0.5f, z0 + s * 0.5f);
                Color ground = new Color(0.72f, 0.70f, 0.66f);
                if (place != null)
                    switch (place.kind)
                    {
                        case PlaceKind.Park: ground = new Color(0.50f, 0.78f, 0.38f); break;
                        case PlaceKind.Plaza: ground = new Color(0.93f, 0.86f, 0.72f); break;
                        case PlaceKind.Docks: ground = new Color(0.62f, 0.63f, 0.66f); break;
                        case PlaceKind.CarLot:
                        case PlaceKind.GasStation: ground = new Color(0.47f, 0.48f, 0.53f); break;
                        case PlaceKind.Construction: ground = new Color(0.78f, 0.66f, 0.48f); break;
                    }
                Box(new Vector3(x0, -0.5f, z0), new Vector3(x0 + s, 0.03f, z0 + s), Toon(new Color(0.78f, 0.77f, 0.74f)), false);
                Box(new Vector3(x0 + MapLayout.Sidewalk, -0.5f, z0 + MapLayout.Sidewalk), new Vector3(x0 + s - MapLayout.Sidewalk, 0.04f, z0 + s - MapLayout.Sidewalk), Toon(ground), false);
            }
            Material lane = Toon(new Color(0.97f, 0.95f, 0.85f));
            for (int k = 0; k <= MapLayout.Blocks; k++)
            {
                float c = MapLayout.StreetCenter(k);
                for (float a = -H + 4f; a < H - 4f; a += 6f)
                {
                    // No lines across the junctions
                    float u = Mathf.Repeat(a + H, MapLayout.BlockSize + MapLayout.StreetWidth);
                    if (u < MapLayout.StreetWidth + 1f || u + 3f > MapLayout.BlockSize + MapLayout.StreetWidth) continue;
                    Box(new Vector3(c - 0.15f, 0f, a), new Vector3(c + 0.15f, 0.02f, a + 3f), lane, false);
                    Box(new Vector3(a, 0f, c - 0.15f), new Vector3(a + 3f, 0.02f, c + 0.15f), lane, false);
                }
            }

            foreach (Building b in map.buildings) BuildingBox(b);
            foreach (Prop p in map.props) PropView(p);
            Harbour(map);
            Skyline();
            Colliders(map);

            Merge();
            Cannons(map);
        }

        private void BuildingBox(Building b)
        {
            Color c = BuildingColours[b.colour % BuildingColours.Length];
            if (b.style == BuildingStyle.CityHall) c = new Color(0.96f, 0.93f, 0.86f);
            if (b.style == BuildingStyle.Unfinished) c = new Color(0.70f, 0.70f, 0.72f);
            Material wall = SeeThrough(c);
            Box(b.min, b.max, wall);
            // Roof cap and a darker band at street level (shop fronts)
            Material cap = SeeThrough(c * 0.82f + new Color(0f, 0f, 0f, 1f));
            Box(new Vector3(b.min.x - 0.25f, b.max.y - 0.5f, b.min.z - 0.25f), new Vector3(b.max.x + 0.25f, b.max.y + 0.25f, b.max.z + 0.25f), cap);
            if (b.style == BuildingStyle.Unfinished) return;
            Material glass = SeeThrough(new Color(0.38f, 0.55f, 0.78f));
            Material shop = SeeThrough(new Color(0.30f, 0.42f, 0.62f));
            float h = b.max.y;
            // Shop windows at street level, window bands above (on the faces the fixed camera sees: south, east, west)
            Box(new Vector3(b.min.x + 0.8f, 0.4f, b.min.z - 0.06f), new Vector3(b.max.x - 0.8f, 2.6f, b.min.z), shop, false);
            for (float y = 4f; y < h - 1.5f; y += 3.6f)
            {
                Box(new Vector3(b.min.x + 0.8f, y, b.min.z - 0.06f), new Vector3(b.max.x - 0.8f, y + 1.4f, b.min.z), glass, false);
                Box(new Vector3(b.min.x - 0.06f, y, b.min.z + 0.8f), new Vector3(b.min.x, y + 1.4f, b.max.z - 0.8f), glass, false);
                Box(new Vector3(b.max.x, y, b.min.z + 0.8f), new Vector3(b.max.x + 0.06f, y + 1.4f, b.max.z - 0.8f), glass, false);
            }
            if (b.style == BuildingStyle.CityHall)
            {
                Material col = SeeThrough(Color.white);
                for (float x = b.min.x + 3f; x < b.max.x - 2f; x += 4.5f)
                    BoxAt(new Vector3(x, 0f, b.min.z - 1.5f), new Vector3(0.9f, 10f, 0.9f), col);
                Box(new Vector3(b.min.x + 1f, 10f, b.min.z - 2.5f), new Vector3(b.max.x - 1f, 11.2f, b.min.z), col);
            }
            // Rooftop clutter on some roofs
            if ((b.colour & 1) == 0 && b.max.x - b.min.x > 8f)
                BoxAt(new Vector3((b.min.x + b.max.x) * 0.5f + 2f, h + 0.25f, (b.min.z + b.max.z) * 0.5f), new Vector3(2.4f, 1.4f, 1.8f), SeeThrough(new Color(0.75f, 0.76f, 0.8f)));
        }

        private void PropView(Prop p)
        {
            Vector3 size = p.max - p.min;
            Vector3 bc = new Vector3((p.min.x + p.max.x) * 0.5f, p.min.y, (p.min.z + p.max.z) * 0.5f);
            bool alongX = size.x >= size.z;
            switch (p.kind)
            {
                case PropKind.Car:
                {
                    Color c = CarColours[p.colour % CarColours.Length];
                    Box(p.min + new Vector3(0f, 0.3f, 0f), new Vector3(p.max.x, p.min.y + 1.0f, p.max.z), Toon(c));
                    Vector3 cab = alongX ? new Vector3(size.x * 0.55f, 0.6f, size.z * 0.9f) : new Vector3(size.x * 0.9f, 0.6f, size.z * 0.55f);
                    BoxAt(bc + new Vector3(0f, 0.95f, 0f), cab, Toon(new Color(0.55f, 0.75f, 0.92f)));
                    Material tyre = Toon(new Color(0.15f, 0.15f, 0.17f));
                    for (int k = 0; k < 4; k++)
                    {
                        float fx = (k & 1) == 0 ? -1f : 1f, fz = (k & 2) == 0 ? -1f : 1f;
                        Vector3 off = alongX ? new Vector3(fx * size.x * 0.32f, 0f, fz * size.z * 0.45f) : new Vector3(fx * size.x * 0.45f, 0f, fz * size.z * 0.32f);
                        BoxAt(bc + off, alongX ? new Vector3(0.7f, 0.6f, 0.3f) : new Vector3(0.3f, 0.6f, 0.7f), tyre, false);
                    }
                    break;
                }
                case PropKind.Dumpster:
                    Box(p.min, p.max - new Vector3(0f, 0.15f, 0f), Toon(p.colour == 0 ? new Color(0.25f, 0.55f, 0.35f) : p.colour == 1 ? new Color(0.3f, 0.4f, 0.7f) : new Color(0.55f, 0.55f, 0.6f)));
                    Box(new Vector3(p.min.x - 0.05f, p.max.y - 0.15f, p.min.z - 0.05f), p.max + new Vector3(0.05f, 0f, 0.05f), Toon(new Color(0.18f, 0.2f, 0.22f)));
                    break;
                case PropKind.Barrier:
                    Box(p.min, p.max, Toon(new Color(0.85f, 0.85f, 0.82f)));
                    Box(new Vector3(p.min.x - 0.02f, p.min.y + 0.55f, p.min.z - 0.02f), new Vector3(p.max.x + 0.02f, p.min.y + 0.75f, p.max.z + 0.02f), Toon(new Color(0.95f, 0.45f, 0.15f)), false);
                    break;
                case PropKind.Crate:
                {
                    Color c = new Color(0.78f, 0.56f, 0.32f) * (0.85f + 0.05f * p.colour);
                    c.a = 1f;
                    Box(p.min, p.max, Toon(c));
                    break;
                }
                case PropKind.Container:
                {
                    Color c = ContainerColours[p.colour % ContainerColours.Length];
                    Box(p.min, p.max, SeeThrough(c));
                    Material rib = SeeThrough(c * 0.8f + new Color(0f, 0f, 0f, 1f));
                    float len = alongX ? size.x : size.z;
                    for (float a = 1f; a < len - 0.5f; a += 2f)
                        if (alongX) Box(new Vector3(p.min.x + a, p.min.y + 0.1f, p.min.z - 0.05f), new Vector3(p.min.x + a + 0.25f, p.max.y - 0.1f, p.max.z + 0.05f), rib, false);
                        else Box(new Vector3(p.min.x - 0.05f, p.min.y + 0.1f, p.min.z + a), new Vector3(p.max.x + 0.05f, p.max.y - 0.1f, p.min.z + a + 0.25f), rib, false);
                    break;
                }
                case PropKind.Planter:
                    Box(p.min, p.max, Toon(new Color(0.82f, 0.80f, 0.76f)));
                    Box(new Vector3(p.min.x + 0.15f, p.max.y, p.min.z + 0.15f), new Vector3(p.max.x - 0.15f, p.max.y + 0.4f, p.max.z - 0.15f), Toon(new Color(0.40f, 0.72f, 0.35f)));
                    break;
                case PropKind.Fountain:
                    Box(p.min, p.max, Toon(new Color(0.88f, 0.86f, 0.82f)));
                    Box(new Vector3(p.min.x + 0.4f, p.max.y - 0.2f, p.min.z + 0.4f), new Vector3(p.max.x - 0.4f, p.max.y + 0.02f, p.max.z - 0.4f), Toon(new Color(0.40f, 0.70f, 0.95f)), false);
                    BoxAt(bc + new Vector3(0f, size.y, 0f), new Vector3(1f, 2.2f, 1f), Toon(new Color(0.88f, 0.86f, 0.82f)));
                    break;
                case PropKind.Statue:
                    BoxAt(bc, new Vector3(size.x, 1.4f, size.z), Toon(new Color(0.85f, 0.83f, 0.78f)));
                    BoxAt(bc + new Vector3(0f, 1.4f, 0f), new Vector3(size.x * 0.55f, size.y - 1.4f, size.z * 0.55f), Toon(new Color(0.75f, 0.55f, 0.3f)));
                    break;
                case PropKind.Tree:
                {
                    Box(p.min, new Vector3(p.max.x, p.min.y + 2.6f, p.max.z), Toon(new Color(0.48f, 0.33f, 0.22f)));
                    GameObject top = GreyboxKit.MeshObject(_static, "Leaves", GreyboxKit.Sphere, SeeThrough(new Color(0.36f, 0.70f, 0.32f)));
                    top.transform.position = bc + new Vector3(0f, 3.6f, 0f);
                    top.transform.localScale = new Vector3(3.4f, 2.8f, 3.4f);
                    break;
                }
                case PropKind.Hedge:
                    Box(p.min, p.max, Toon(new Color(0.30f, 0.62f, 0.30f)));
                    break;
                case PropKind.Pond:
                    Box(p.min - new Vector3(0.4f, 0f, 0.4f), new Vector3(p.max.x + 0.4f, p.min.y + 0.25f, p.max.z + 0.4f), Toon(new Color(0.82f, 0.80f, 0.74f)), false);
                    Box(new Vector3(p.min.x, p.min.y, p.min.z), new Vector3(p.max.x, p.min.y + 0.3f, p.max.z), Toon(new Color(0.35f, 0.65f, 0.92f)), false);
                    break;
                case PropKind.Bandstand:
                case PropKind.Steps:
                    Box(p.min, p.max, Toon(new Color(0.95f, 0.93f, 0.88f)));
                    break;
                case PropKind.Stall:
                {
                    Color c = CarColours[p.colour % CarColours.Length];
                    Box(p.min, new Vector3(p.max.x, p.min.y + 1.1f, p.max.z), Toon(new Color(0.75f, 0.55f, 0.35f)));
                    Box(new Vector3(p.min.x - 0.2f, p.max.y - 0.25f, p.min.z - 0.3f), new Vector3(p.max.x + 0.2f, p.max.y, p.max.z + 0.3f), SeeThrough(c));
                    break;
                }
                case PropKind.Pump:
                    Box(p.min, p.max, Toon(new Color(0.92f, 0.25f, 0.25f)));
                    Box(new Vector3(p.min.x - 0.02f, p.max.y - 0.5f, p.min.z - 0.02f), new Vector3(p.max.x + 0.02f, p.max.y - 0.2f, p.max.z + 0.02f), Toon(Color.white), false);
                    break;
                case PropKind.Canopy:
                    Box(p.min, p.max, SeeThrough(new Color(0.95f, 0.95f, 0.95f)));
                    Box(new Vector3(p.min.x - 0.05f, p.min.y, p.min.z - 0.05f), new Vector3(p.max.x + 0.05f, p.min.y + 0.25f, p.max.z + 0.05f), SeeThrough(new Color(0.92f, 0.3f, 0.25f)), false);
                    break;
                case PropKind.Platform:
                case PropKind.Plank:
                    Box(p.min, p.max, Toon(new Color(0.85f, 0.70f, 0.40f)));
                    break;
                case PropKind.Pipes:
                    Box(p.min, p.max, Toon(new Color(0.55f, 0.58f, 0.62f)));
                    break;
                case PropKind.Mixer:
                    Box(p.min, p.max, Toon(new Color(0.98f, 0.60f, 0.18f)));
                    break;
                case PropKind.Post:
                    Box(p.min, p.max, Toon(new Color(0.6f, 0.62f, 0.66f)));
                    break;
                default:
                    Box(p.min, p.max, Toon(Color.grey));
                    break;
            }
        }

        private void Harbour(MapLayout map)
        {
            float H = MapLayout.Half;
            Box(new Vector3(-H - 200f, -1.2f, MapLayout.PierZ - 200f), new Vector3(H + 200f, -0.35f, -H), Toon(new Color(0.30f, 0.62f, 0.90f)), false);
            // The quay wall along the city's south edge
            Box(new Vector3(-H, -1.2f, -H - 1.5f), new Vector3(H, 0.05f, -H), Toon(new Color(0.72f, 0.70f, 0.66f)));
            // Pier deck on posts, a rail round it
            Material wood = Toon(new Color(0.72f, 0.52f, 0.34f));
            Box(new Vector3(map.pierMin.x, -0.4f, map.pierMin.y), new Vector3(map.pierMax.x, 0f, map.pierMax.y), wood);
            Box(new Vector3(-4f, -0.4f, map.pierMax.y), new Vector3(4f, 0f, -H), wood);
            Material rail = Toon(new Color(0.95f, 0.95f, 0.92f));
            Box(new Vector3(map.pierMin.x, 0f, map.pierMin.y), new Vector3(map.pierMax.x, 1.1f, map.pierMin.y + 0.2f), rail, false);
            Box(new Vector3(map.pierMin.x, 0f, map.pierMin.y), new Vector3(map.pierMin.x + 0.2f, 1.1f, map.pierMax.y), rail, false);
            Box(new Vector3(map.pierMax.x - 0.2f, 0f, map.pierMin.y), new Vector3(map.pierMax.x, 1.1f, map.pierMax.y), rail, false);
            for (float x = map.pierMin.x + 2f; x < map.pierMax.x; x += 6f)
            {
                BoxAt(new Vector3(x, -1.2f, map.pierMin.y + 0.5f), new Vector3(0.5f, 0.9f, 0.5f), wood, false);
                BoxAt(new Vector3(x, -1.2f, map.pierMax.y - 0.5f), new Vector3(0.5f, 0.9f, 0.5f), wood, false);
            }
        }

        /// <summary>Tall towers beyond the edge walls, so the city does not stop at a cliff (GDD: tall towers ring the map).</summary>
        private void Skyline()
        {
            float H = MapLayout.Half;
            MatchRandom rng = new MatchRandom(77);
            for (float a = -H - 30f; a < H + 30f; a += 18f)
            {
                float h1 = rng.Range(28f, 55f), h2 = rng.Range(28f, 55f), h3 = rng.Range(28f, 55f);
                Color c1 = BuildingColours[rng.Range(0, BuildingColours.Length)], c2 = BuildingColours[rng.Range(0, BuildingColours.Length)], c3 = BuildingColours[rng.Range(0, BuildingColours.Length)];
                Box(new Vector3(a, 0f, H + 4f), new Vector3(a + 15f, h1, H + 24f), Toon(c1));
                Box(new Vector3(-H - 24f, 0f, a), new Vector3(-H - 4f, h2, a + 15f), Toon(c2));
                Box(new Vector3(H + 4f, 0f, a), new Vector3(H + 24f, h3, a + 15f), Toon(c3));
            }
            // A low concrete barrier along the three land edges (the walls the fighters bump into)
            Material conc = Toon(new Color(0.82f, 0.82f, 0.80f));
            Box(new Vector3(-H, 0f, H - 0.6f), new Vector3(H, 1.1f, H), conc);
            Box(new Vector3(-H, 0f, -H), new Vector3(-H + 0.6f, 1.1f, H), conc);
            Box(new Vector3(H - 0.6f, 0f, -H), new Vector3(H, 1.1f, H), conc);
        }

        /// <summary>
        /// Merges the thousands of blockout boxes into one mesh per material, shadow setting and 120 m square of the
        /// city: a few dozen renderers instead of several thousand, so culling and draw calls stay cheap on phones.
        /// </summary>
        private void Merge()
        {
            var groups = new Dictionary<(Material, bool, int), List<CombineInstance>>();
            int before = 0;
            foreach (MeshRenderer r in _static.GetComponentsInChildren<MeshRenderer>())
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null || r.sharedMaterial == null) continue;
                before++;
                Vector3 c = r.transform.position;
                int chunk = Mathf.FloorToInt((c.x + 400f) / 120f) * 64 + Mathf.FloorToInt((c.z + 400f) / 120f);
                var key = (r.sharedMaterial, r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off, chunk);
                if (!groups.TryGetValue(key, out List<CombineInstance> list)) groups[key] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = f.sharedMesh, transform = r.transform.localToWorldMatrix });
            }
            for (int i = _static.childCount - 1; i >= 0; i--) GreyboxKit.Kill(_static.GetChild(i).gameObject);
            foreach (var kv in groups)
            {
                Mesh m = new Mesh { name = "City " + kv.Key.Item1.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.CombineMeshes(kv.Value.ToArray(), true, true);
                GameObject go = new GameObject(m.name);
                go.transform.SetParent(_static, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = m;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = kv.Key.Item1;
                mr.shadowCastingMode = kv.Key.Item2 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            MergedFrom = before;
            MergedTo = groups.Count;
        }

        /// <summary>Boxes before the merge and renderers after it (for the probe).</summary>
        public int MergedFrom { get; private set; }
        public int MergedTo { get; private set; }

        /// <summary>Box colliders for every solid (one object), so ragdolls lie on roofs and crates.</summary>
        private void Colliders(MapLayout map)
        {
            _colliders = new GameObject("Colliders");
            _colliders.transform.SetParent(transform, false);
            _colliders.isStatic = true;
            BoxCollider ground = _colliders.AddComponent<BoxCollider>();
            ground.center = new Vector3(0f, -0.5f, -20f);
            ground.size = new Vector3(MapLayout.Half * 2f + 100f, 1f, MapLayout.Half * 2f + 140f);
            MapCollision c = map.collision;
            for (int i = 0; i < c.Count; i++)
            {
                Solid s = c[i];
                if ((s.flags & (SolidFlags.Move | SolidFlags.Walkable)) == 0) continue;
                BoxCollider b = _colliders.AddComponent<BoxCollider>();
                b.center = (s.min + s.max) * 0.5f;
                b.size = s.max - s.min;
            }
        }

        /// <summary>One big toy cannon per seat on the pier (GDD), with a barrel that turns to its fighter's aim.</summary>
        private void Cannons(MapLayout map)
        {
            Transform root = new GameObject("Cannons").transform;
            root.SetParent(transform, false);
            Material wood = Toon(new Color(0.72f, 0.42f, 0.22f));
            Material iron = Toon(new Color(0.24f, 0.26f, 0.34f));
            Material gold = Toon(new Color(1f, 0.78f, 0.24f));
            Mesh barrel = GreyboxKit.LatheY("Barrel", new[] { new Vector2(0.55f, 0f), new Vector2(0.52f, 1.6f), new Vector2(0.42f, 2.6f), new Vector2(0.5f, 2.75f), new Vector2(0.5f, 2.9f), new Vector2(0.32f, 2.9f), new Vector2(0.3f, 0.4f) }, 14);
            CannonBarrels = new Transform[map.cannons.Length];
            for (int k = 0; k < map.cannons.Length; k++)
            {
                Transform c = new GameObject("Cannon " + k).transform;
                c.SetParent(root, false);
                c.position = map.cannons[k];
                GreyboxKit.Box(c, "Carriage", new Vector3(0f, 0.45f, 0f), new Vector3(1.5f, 0.6f, 2.1f), Quaternion.identity, wood);
                foreach (float x in new[] { -0.85f, 0.85f })
                foreach (float z in new[] { -0.6f, 0.6f })
                    GreyboxKit.Box(c, "Wheel", new Vector3(x, 0.4f, z), new Vector3(0.15f, 0.8f, 0.8f), Quaternion.identity, iron);
                Transform pivot = new GameObject("Pivot").transform;
                pivot.SetParent(c, false);
                pivot.localPosition = new Vector3(0f, 1.0f, 0f);
                GameObject b = GreyboxKit.MeshObject(pivot, "Barrel", barrel, iron);
                b.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                GameObject ring = GreyboxKit.Box(pivot, "Ring", new Vector3(0f, 0f, 2.75f), new Vector3(1.05f, 1.05f, 0.18f), Quaternion.identity, gold);
                pivot.localRotation = Quaternion.Euler(-40f, 0f, 0f);
                CannonBarrels[k] = pivot;
            }
        }

        /// <summary>Points a cannon's barrel at an aim point (heading and a lob that rises with distance).</summary>
        public void AimCannon(int index, Vector3 target)
        {
            if (CannonBarrels == null || index < 0 || index >= CannonBarrels.Length) return;
            Transform pivot = CannonBarrels[index];
            Vector3 d = target - pivot.position;
            float dist = new Vector2(d.x, d.z).magnitude;
            float pitch = Mathf.Lerp(-30f, -55f, Mathf.Clamp01(dist / 400f));
            Quaternion want = Quaternion.Euler(pitch, FighterInput.DirectionToYaw(d), 0f);
            pivot.rotation = Quaternion.Slerp(pivot.rotation, want, 1f - Mathf.Exp(-Time.deltaTime * 10f));
        }
    }
}
