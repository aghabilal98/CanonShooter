using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CannonCity
{
    /// <summary>
    /// Dresses Map 1 with the city kit's art (Polygon Mini City, the towers pack): every building box gets the kit
    /// building whose shape fits it best, stretched to the box, its front to the street; cars, trees, dumpsters,
    /// planters, barriers, pumps, hedges, crates and stalls become their models, fitted to the boxes the rules collide
    /// with; street lights, benches, hydrants, bins and mailboxes line the sidewalks, traffic lights stand at the
    /// junctions, roofs get air conditioners, dishes and water towers, towers ring the map and clouds drift over it.
    /// The props modelled in Blender (PropKit) add water towers and solar panels on roofs, striped awnings over shop
    /// fronts, fire escapes up walk-ups and power poles with sagging wires along the sidewalks.
    /// Decorations have no collision (they are thin or small). Everything is static-batched at the end, so the whole
    /// dressing costs a few dozen draw calls. Without a city kit MapView keeps its box blockout.
    /// </summary>
    public sealed class MapDresser
    {
        /// <summary>The kit buildings' fronts face +z in their own space; this turns them to the street.</summary>
        private const float FrontYaw = 180f;

        private readonly CityKit _kit;
        private readonly Transform _root;
        private readonly System.Random _rng = new System.Random(1234);
        private readonly Dictionary<Material, Material> _clear = new Dictionary<Material, Material>();

        public int Placed { get; private set; }

        public static bool Available => CityKit.Current != null && CityKit.Current.buildings.Count > 0;

        public MapDresser(Transform parent)
        {
            _kit = CityKit.Current;
            _root = new GameObject("Dressing").transform;
            _root.SetParent(parent, false);
        }

        // ------------------------------------------------------------------ placing

        /// <summary>
        /// Places a piece standing on <paramref name="bottomCenter"/>, turned by <paramref name="yaw"/>. With
        /// <paramref name="fit"/> it is stretched so its footprint (x across, z deep, in the piece's own frame) and its
        /// height above the ground match exactly.
        /// </summary>
        private GameObject Place(CityKit.Piece p, Vector3 bottomCenter, float yaw, Vector3? fit, bool seeThrough, bool shadows, Transform parent = null)
        {
            if (p == null || p.prefab == null) return null;
            GameObject holder = new GameObject(p.prefab.name);
            holder.transform.SetParent(parent != null ? parent : _root, false);
            holder.transform.SetPositionAndRotation(bottomCenter, Quaternion.Euler(0f, yaw + p.yaw, 0f));
            GameObject go = Object.Instantiate(p.prefab, holder.transform, false);
            float k = Mathf.Max(1e-4f, p.scale);
            Vector3 scale = Vector3.one * k;
            float sink = p.sink;
            if (fit.HasValue)
            {
                Vector3 f = fit.Value;
                float sx = f.x / Mathf.Max(0.01f, p.size.x), sz = f.z / Mathf.Max(0.01f, p.size.z);
                float sy = f.y / Mathf.Max(0.01f, p.size.y - p.sink);
                scale = new Vector3(k * sx, k * sy, k * sz);
                sink = p.sink * sy;
            }
            go.transform.localScale = scale;
            Vector3 b = p.baseOffset / k;
            go.transform.localPosition = -new Vector3(b.x * scale.x, b.y * scale.y + sink, b.z * scale.z);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) GreyboxKit.Kill(c);
            foreach (LODGroup l in go.GetComponentsInChildren<LODGroup>(true)) GreyboxKit.Kill(l);
            _kit.ApplyLook(go);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                if (!seeThrough) continue;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = Clear(mats[i]);
                r.sharedMaterials = mats;
            }
            // Pieces placed elsewhere (a car's wreck) are not part of the dressing
            if (parent == null) Placed++;
            return holder;
        }

        /// <summary>A copy of a toon material that cuts the see-through hole round the followed fighter.</summary>
        private Material Clear(Material m)
        {
            if (m == null || !m.HasProperty("_SeeThrough")) return m;
            if (_clear.TryGetValue(m, out Material c)) return c;
            c = new Material(m) { name = m.name + " (see-through)" };
            c.SetFloat("_SeeThrough", 1f);
            _clear[m] = c;
            return c;
        }

        /// <summary>Places a piece fitted into an axis-aligned box, its long side along the box's long side.</summary>
        private GameObject FitBox(CityKit.Piece p, Vector3 min, Vector3 max, bool seeThrough, bool shadows, bool flip = false, Transform parent = null)
        {
            if (p == null) return null;
            Vector3 size = max - min;
            bool boxAlongX = size.x >= size.z, pieceAlongX = p.size.x >= p.size.z;
            // Turn 90 degrees when the piece's long side and the box's do not agree
            bool turn = boxAlongX != pieceAlongX;
            float yaw = (turn ? 90f : 0f) + (flip ? 180f : 0f);
            Vector3 fit = turn ? new Vector3(size.z, size.y, size.x) : size;
            Vector3 bottom = new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
            return Place(p, bottom, yaw, fit, seeThrough, shadows, parent);
        }

        private CityKit.Piece Pick(List<CityKit.Piece> list) => list == null || list.Count == 0 ? null : list[_rng.Next(list.Count)];

        // ------------------------------------------------------------------ buildings

        /// <summary>
        /// A kit building whose roof matches a collision box (session 11): flat enough, and little rising above its
        /// main roof (<see cref="CannonSettings.kitRoofFlat"/>, <see cref="CannonSettings.kitRoofRaised"/>). Pieces
        /// measured before session 11 (no roof) are taken as they are.
        /// </summary>
        private static bool FlatRoof(CityKit.Piece p)
        {
            if (p == null || p.roof <= 0f) return p != null;
            CannonSettings cfg = CannonSettings.Current;
            return p.flat >= cfg.kitRoofFlat && p.raised <= cfg.kitRoofRaised;
        }

        /// <summary>The kit building that stretches least to fill the box, its front to the nearest street. False: keep the box.</summary>
        public bool DressBuilding(Building b)
        {
            if (b.style == BuildingStyle.Unfinished) return false;
            Vector3 size = b.max - b.min;
            Vector3 c = (b.min + b.max) * 0.5f;
            Vector3 front = StreetSide(b);
            bool sideways = Mathf.Abs(front.x) > 0.5f;
            Vector3 fit = sideways ? new Vector3(size.z, size.y, size.x) : new Vector3(size.x, size.y, size.z);

            List<CityKit.Piece> pool = size.y > 22f && _kit.tallBuildings.Exists(FlatRoof) ? _kit.tallBuildings : _kit.buildings;
            CityKit.Piece best = null;
            if (b.style == BuildingStyle.CityHall) best = _kit.buildings.Find(p => p.prefab != null && p.prefab.name.Contains("CityHall") && FlatRoof(p));
            if (best == null)
            {
                // The three that stretch least, one of them at random so neighbours differ
                var scored = new List<(float, CityKit.Piece)>();
                foreach (CityKit.Piece p in pool)
                {
                    if (p == null || p.prefab == null || p.prefab.name.Contains("CityHall") || p.prefab.name.Contains("Church") || !FlatRoof(p)) continue;
                    float stretch = Mathf.Abs(Mathf.Log(fit.x / Mathf.Max(0.1f, p.size.x))) + Mathf.Abs(Mathf.Log(fit.z / Mathf.Max(0.1f, p.size.z)))
                                    + 0.6f * Mathf.Abs(Mathf.Log(fit.y / Mathf.Max(0.1f, p.FitHeight - p.sink)));
                    scored.Add((stretch, p));
                }
                if (scored.Count == 0) return false;
                scored.Sort((x, y) => x.Item1.CompareTo(y.Item1));
                best = scored[_rng.Next(Mathf.Min(3, scored.Count))].Item2;
            }
            float yaw = FighterInput.DirectionToYaw(front) + FrontYaw;
            // Up to its main roof, not its highest point, so the roof drawn is the box's top that fighters walk on
            // (session 11: they walked on air above lower roofs)
            Vector3 byRoof = new Vector3(fit.x, fit.y * (best.size.y - best.sink) / Mathf.Max(0.1f, best.FitHeight - best.sink), fit.z);
            Place(best, new Vector3(c.x, 0f, c.z), yaw, byRoof, true, true);

            // Rooftop clutter on some roofs (at the pieces' own scale)
            if ((b.colour & 1) == 0 && size.x > 9f && size.z > 9f && _kit.rooftopProps.Count > 0)
            {
                CityKit.Piece r = Pick(_kit.rooftopProps);
                Vector3 at = new Vector3(c.x + (float)(_rng.NextDouble() - 0.5) * size.x * 0.4f, b.max.y, c.z + (float)(_rng.NextDouble() - 0.5) * size.z * 0.4f);
                if (r != null && r.size.x < size.x * 0.6f && r.size.z < size.z * 0.6f) Place(r, at, _rng.Next(4) * 90f, null, true, true);
            }
            else if (size.x > 8f && size.z > 8f) Rooftop(b);
            Facade(b, front);
            return true;
        }

        // ------------------------------------------------------------------ Blender props (PropKit)

        /// <summary>Awning stripes, one colour per shop, with white (owner's reference: a cartoon New York street).</summary>
        private static readonly Color[] AwningColours =
        {
            new Color(0.88f, 0.2f, 0.22f), new Color(0.2f, 0.62f, 0.38f), new Color(0.22f, 0.45f, 0.85f),
            new Color(0.98f, 0.55f, 0.15f), new Color(0.12f, 0.6f, 0.62f), new Color(0.62f, 0.3f, 0.75f)
        };

        private GameObject PlaceProp(string name, Vector3 at, float yaw, Color paint, Color second, bool seeThrough, bool shadows = true, Transform parent = null)
        {
            GameObject go = PropKit.Spawn(name, parent != null ? parent : _root, paint, second, shadows, seeThrough);
            if (go == null) return null;
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Placed++;
            return go;
        }

        /// <summary>A water tower on a walk-up's roof, or solar panels on a lower one.</summary>
        private void Rooftop(Building b)
        {
            Vector3 size = b.max - b.min, c = (b.min + b.max) * 0.5f;
            Vector3 at = new Vector3(c.x + (_rng.Next(2) * 2 - 1) * size.x * 0.22f, b.max.y, c.z + (_rng.Next(2) * 2 - 1) * size.z * 0.22f);
            if (b.style != BuildingStyle.Warehouse && b.max.y > 8f && b.max.y < 32f && _rng.NextDouble() < 0.6)
                PlaceProp("WaterTower", at, _rng.Next(4) * 90f, Color.white, Color.white, true);
            else if (_rng.NextDouble() < 0.5)
                PlaceProp("SolarPanel", at, _rng.Next(4) * 90f, Color.white, Color.white, true);
        }

        /// <summary>Striped awnings over a shop's ground floor and a fire escape up a walk-up's street wall.</summary>
        private void Facade(Building b, Vector3 front)
        {
            Vector3 size = b.max - b.min, c = (b.min + b.max) * 0.5f;
            Vector3 along = new Vector3(front.z, 0f, -front.x);
            float width = Mathf.Abs(Vector3.Dot(size, along)), depth = Mathf.Abs(Vector3.Dot(size, front));
            Vector3 wall = new Vector3(c.x, 0f, c.z) + front * (depth * 0.5f + 0.02f);
            float yaw = FighterInput.DirectionToYaw(front);
            bool shop = b.style == BuildingStyle.Shop || (b.style == BuildingStyle.House && _rng.NextDouble() < 0.35);
            if (shop && width > 5f)
            {
                int n = Mathf.Clamp(Mathf.FloorToInt((width - 1.5f) / 4.6f), 1, 4);
                Color stripe = AwningColours[_rng.Next(AwningColours.Length)];
                for (int i = 0; i < n; i++)
                {
                    float u = (i + 0.5f) / n - 0.5f;
                    PlaceProp("Awning", wall + along * (u * width) + Vector3.up * 3.1f, yaw, stripe, new Color(0.98f, 0.97f, 0.93f), true);
                }
            }
            bool walkUp = (b.style == BuildingStyle.House || b.style == BuildingStyle.Tower) && b.max.y >= 9f && width > 8f;
            if (walkUp && _rng.NextDouble() < 0.5)
            {
                float side = (_rng.Next(2) * 2 - 1) * (width * 0.5f - 2.2f);
                for (float h = 3.6f; h + 1.6f < b.max.y && h < 30f; h += 3f)
                    PlaceProp("FireEscape", wall + along * side + Vector3.up * h, yaw, Color.white, Color.white, true);
            }
        }

        /// <summary>
        /// Wooden power poles along the south sidewalk of each block with sagging wires between them (owner's
        /// reference picture); the wires of the whole city are one mesh.
        /// </summary>
        public void PowerLines(MapLayout map)
        {
            if (!PropKit.Has("UtilityPole")) return;
            var wires = new List<(Vector3 a, Vector3 b)>();
            var tops = new Vector3[3];
            var last = new Vector3[3];
            float sw = MapLayout.Sidewalk;
            for (int j = 0; j < MapLayout.Blocks; j++)
            for (int i = 0; i < MapLayout.Blocks; i++)
            {
                float x0 = MapLayout.BlockMin(i), z0 = MapLayout.BlockMin(j), s = MapLayout.BlockSize;
                MapPlace place = map.PlaceAt(x0 + s * 0.5f, z0 + s * 0.5f);
                if (place != null && (place.kind == PlaceKind.Park || place.kind == PlaceKind.Docks)) continue;
                bool chain = false;
                // Between the street lights (every 22 m from 9 m in), clear of the corners
                for (float a = 15.5f; a < s - 6f; a += 22f)
                {
                    Vector3 at = new Vector3(x0 + a, 0.04f, z0 + sw * 0.22f);
                    if (map.collision.Blocked(at, 0.4f, 2f, 0.1f))
                    {
                        chain = false;
                        continue;
                    }
                    GameObject pole = PlaceProp("UtilityPole", at, 90f, Color.white, Color.white, false);
                    if (pole == null) return;
                    bool ok = true;
                    for (int w = 0; w < 3; w++)
                    {
                        Transform t = PropKit.Find(pole.transform, "Wire" + w);
                        if (t == null) { ok = false; break; }
                        tops[w] = t.position;
                    }
                    if (ok && chain)
                        for (int w = 0; w < 3; w++) wires.Add((last[w], tops[w]));
                    chain = ok;
                    for (int w = 0; w < 3; w++) last[w] = tops[w];
                }
            }
            if (wires.Count == 0) return;
            Mesh mesh = WireMesh(wires);
            GameObject go = GreyboxKit.MeshObject(_root, "PowerLines", mesh, GreyboxKit.Toon(new Color(0.09f, 0.09f, 0.12f)));
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Sagging wires as thin crossed ribbons, ten segments a span.</summary>
        private static Mesh WireMesh(List<(Vector3 a, Vector3 b)> wires)
        {
            const int seg = 10;
            const float r = 0.025f;
            var v = new List<Vector3>(wires.Count * (seg + 1) * 4);
            var t = new List<int>(wires.Count * seg * 12);
            foreach ((Vector3 a, Vector3 b) in wires)
            {
                float sag = Vector3.Distance(a, b) * 0.028f;
                int start = v.Count;
                for (int k = 0; k <= seg; k++)
                {
                    float u = k / (float)seg;
                    Vector3 p = Vector3.Lerp(a, b, u) + Vector3.down * (4f * sag * u * (1f - u));
                    Vector3 side = Vector3.Cross(b - a, Vector3.up).normalized * r;
                    v.Add(p - side); v.Add(p + side);
                    v.Add(p + Vector3.up * r); v.Add(p - Vector3.up * r);
                }
                for (int k = 0; k < seg; k++)
                {
                    int p0 = start + k * 4, p1 = p0 + 4;
                    t.Add(p0); t.Add(p1); t.Add(p0 + 1); t.Add(p0 + 1); t.Add(p1); t.Add(p1 + 1);
                    t.Add(p0 + 2); t.Add(p1 + 2); t.Add(p0 + 3); t.Add(p0 + 3); t.Add(p1 + 2); t.Add(p1 + 3);
                }
            }
            Mesh m = new Mesh { name = "PowerLines" };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>The outward direction of the building's side that faces a street (south first: the camera sees it).</summary>
        private static Vector3 StreetSide(Building b)
        {
            Vector3 c = (b.min + b.max) * 0.5f;
            Vector3 s = b.max - b.min;
            Vector3[] dirs = { Vector3.back, Vector3.left, Vector3.right, Vector3.forward };
            foreach (Vector3 d in dirs)
            {
                Vector3 probe = c + new Vector3(d.x * (s.x * 0.5f + 5f), 0f, d.z * (s.z * 0.5f + 5f));
                if (MapLayout.OnStreet(probe.x, probe.z)) return d;
            }
            return Vector3.back;
        }

        // ------------------------------------------------------------------ props

        /// <summary>A dressed car (session 19: they break): the piece placed for it, so its wreck can be the same model.</summary>
        public struct CarArt
        {
            public GameObject holder;
            public CityKit.Piece piece;
            public bool flip;
            /// <summary>A Blender vehicle instead of a kit piece (session 19: the truck, the police car), its turn and colours.</summary>
            public string prop;
            public float yaw;
            public Color paint, second;
        }

        /// <summary>The cars' art, by their prop's index (the ones <see cref="DressProp"/> was given an index for).</summary>
        public readonly Dictionary<int, CarArt> Cars = new Dictionary<int, CarArt>();
        /// <summary>The crates' and barriers' art by their prop's index (session 19: they break, and their model goes).</summary>
        public readonly Dictionary<int, GameObject> Breakables = new Dictionary<int, GameObject>();
        private readonly Dictionary<Material, Material> _burnt = new Dictionary<Material, Material>();

        /// <summary>
        /// A burnt copy of a car's model in <paramref name="parent"/> (session 19): the same piece fitted to the same
        /// box, every colour scorched dark. Null when the car has no art.
        /// </summary>
        public GameObject Wreck(int prop, Prop p, Transform parent)
        {
            if (!Cars.TryGetValue(prop, out CarArt art)) return null;
            GameObject go = art.prop != null ? FitProp(art.prop, p.min, p.max, art.yaw, art.paint, art.second, false, true, parent)
                : art.piece != null ? FitBox(art.piece, p.min, p.max, false, true, art.flip, parent) : null;
            if (go == null) return null;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = Burnt(mats[i]);
                r.sharedMaterials = mats;
            }
            return go;
        }

        private Material Burnt(Material m)
        {
            if (m == null) return null;
            if (_burnt.TryGetValue(m, out Material b)) return b;
            b = new Material(m) { name = m.name + " (burnt)" };
            Color soot = new Color(0.16f, 0.13f, 0.12f);
            if (b.HasProperty("_BaseColor")) b.SetColor("_BaseColor", b.GetColor("_BaseColor") * soot * 1.6f);
            if (b.HasProperty("_Color")) b.SetColor("_Color", b.GetColor("_Color") * soot * 1.6f);
            if (b.HasProperty("_EmissionColor")) b.SetColor("_EmissionColor", Color.black);
            _burnt[m] = b;
            return b;
        }

        private bool Keep(int index, GameObject placed)
        {
            if (placed != null && index >= 0) Breakables[index] = placed;
            return placed != null;
        }

        /// <summary>The kit's model for a prop, fitted to its collision box. False: MapView draws its box. <paramref name="index"/>: the prop's, to find a car's art again.</summary>
        public bool DressProp(Prop p, int index = -1)
        {
            Vector3 size = p.max - p.min;
            bool flip = (p.colour & 1) == 1;
            switch (p.kind)
            {
                case PropKind.Car:
                {
                    // Session 19: the lane trucks and the checkpoints' police cars are Blender models (long along x)
                    string blender = p.colour == MapLayout.PoliceColour ? "PoliceCar" : Mathf.Max(size.x, size.z) > 6f ? "Truck" : null;
                    if (blender != null && PropKit.Has(blender))
                    {
                        float yaw = (size.x >= size.z ? 0f : 90f) + (flip ? 180f : 0f);
                        bool police = blender == "PoliceCar";
                        Color paint = police ? new Color(0.95f, 0.18f, 0.2f) : MapView.CarColours[p.colour % MapView.CarColours.Length];
                        Color second = police ? new Color(0.2f, 0.45f, 1f) : new Color(0.9f, 0.9f, 0.88f);
                        GameObject made = FitProp(blender, p.min, p.max, yaw, paint, second, false);
                        if (made != null)
                        {
                            if (index >= 0) Cars[index] = new CarArt { holder = made, prop = blender, yaw = yaw, paint = paint, second = second };
                            return true;
                        }
                    }
                    bool big = Mathf.Max(size.x, size.z) > 6f && _kit.bigVehicles.Count > 0;
                    CityKit.Piece car = Pick(big ? _kit.bigVehicles : _kit.cars);
                    GameObject placed = FitBox(car, p.min, p.max, false, true, flip);
                    if (placed != null && index >= 0) Cars[index] = new CarArt { holder = placed, piece = car, flip = flip };
                    return placed != null;
                }
                case PropKind.Tree:
                {
                    CityKit.Piece tree = Pick(_kit.trees);
                    if (tree == null) return false;
                    Vector3 c = new Vector3((p.min.x + p.max.x) * 0.5f, p.min.y, (p.min.z + p.max.z) * 0.5f);
                    return Place(tree, c, _rng.Next(360), null, true, true) != null;
                }
                case PropKind.Dumpster: return FitBox(_kit.dumpster, p.min, p.max, false, true, flip) != null;
                case PropKind.Planter: return FitBox(_kit.planter, p.min, p.max + new Vector3(0f, 0.5f, 0f), false, true) != null;
                case PropKind.Barrier: return Keep(index, FitBox(_kit.barrier, p.min, p.max, false, true, flip));
                case PropKind.Pump: return FitBox(_kit.petrolPump, p.min, p.max, false, true) != null;
                case PropKind.Crate: return Keep(index, FitBox(_kit.crate, p.min, p.max, false, true, flip));
                case PropKind.Stall: return FitBox(_kit.hotdogCart, p.min, p.max, false, true, flip) != null;
                case PropKind.Hedge:
                {
                    // A row of bushes along the hedge
                    if (_kit.bushes.Count == 0) return false;
                    bool alongX = size.x >= size.z;
                    float len = alongX ? size.x : size.z;
                    int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.5f));
                    for (int i = 0; i < n; i++)
                    {
                        float a = (i + 0.5f) / n;
                        Vector3 at = alongX ? new Vector3(Mathf.Lerp(p.min.x, p.max.x, a), p.min.y, (p.min.z + p.max.z) * 0.5f)
                                            : new Vector3((p.min.x + p.max.x) * 0.5f, p.min.y, Mathf.Lerp(p.min.z, p.max.z, a));
                        float w = Mathf.Min(size.x, size.z) * 1.2f;
                        Place(Pick(_kit.bushes), at, _rng.Next(360), new Vector3(Mathf.Max(w, len / n * 1.3f), size.y, Mathf.Max(w, len / n * 1.3f)), false, true);
                    }
                    return true;
                }
                case PropKind.Shelter:
                {
                    // Its open side to the road: the street whose middle is nearest across its short side
                    bool acrossX = size.x < size.z;
                    float c = acrossX ? (p.min.x + p.max.x) * 0.5f : (p.min.z + p.max.z) * 0.5f;
                    float road = Mathf.Sign(NearestStreet(c) - c);
                    Vector3 face = acrossX ? new Vector3(road, 0f, 0f) : new Vector3(0f, 0f, road);
                    return FitProp("BusShelter", p.min, p.max, FighterInput.DirectionToYaw(face), MapView.NeonColours[p.colour % MapView.NeonColours.Length], Color.white, true) != null;
                }
                case PropKind.Sandbags:
                    // The Blender wall is long along x: turned to lie along the box
                    return Keep(-1, FitProp("Sandbags", p.min, p.max, size.x >= size.z ? 0f : 90f, new Color(0.72f, 0.64f, 0.45f), new Color(0.45f, 0.38f, 0.26f), false));
                case PropKind.Kiosk:
                    return FitProp("Kiosk", p.min, p.max, (p.colour % 4) * 90f, MapView.CarColours[p.colour % MapView.CarColours.Length],
                        MapView.NeonColours[p.colour % MapView.NeonColours.Length], true) != null;
                case PropKind.Wall:
                {
                    // One piece stretched along the wall (its courses run lengthwise); a garden wall is see-through, a low one is cover
                    bool garden = size.y > 1.5f;
                    return FitProp(garden ? "WallGarden" : "WallLow", p.min, p.max, size.x >= size.z ? 0f : 90f,
                        MapView.WallColours[p.colour % MapView.WallColours.Length], Color.white, garden) != null;
                }
                case PropKind.Steps:
                    // The junctions' and courtyards' islands under a monument; the other steps stay boxes
                    return size.y < 0.5f && Mathf.Abs(size.x - size.z) < 0.1f && FitProp("Island", p.min, p.max, 0f, new Color(0.95f, 0.45f, 0.55f), Color.white, false) != null;
                case PropKind.Statue:
                {
                    Color metal = MapView.StatueColours[p.colour % MapView.StatueColours.Length];
                    if (size.x < 3f)
                    {
                        // On its own plinth, scaled by its height
                        Vector3 own = PropSize("Statue");
                        if (own.y <= 0f) return false;
                        float k = size.y / own.y;
                        Vector3 c = (p.min + p.max) * 0.5f;
                        Vector3 half = new Vector3(own.x * k * 0.5f, 0f, own.z * k * 0.5f);
                        return FitProp("Statue", new Vector3(c.x, p.min.y, c.z) - half, new Vector3(c.x, p.max.y, c.z) + half, 180f, metal, Color.white, false) != null;
                    }
                    // A junction's monument: the stepped base, the figure on it
                    const float plinth = 1.4f;
                    if (FitProp("StatueBase", p.min, new Vector3(p.max.x, p.min.y + plinth, p.max.z), 0f, metal, Color.white, false) == null) return false;
                    Vector3 fig = PropSize("Statue");
                    float h = size.y - plinth, s = fig.y > 0f ? h / fig.y : 1f;
                    Vector3 mid = (p.min + p.max) * 0.5f, half2 = new Vector3(fig.x * s * 0.5f, 0f, fig.z * s * 0.5f);
                    FitProp("Statue", new Vector3(mid.x, p.min.y + plinth, mid.z) - half2, new Vector3(mid.x, p.max.y, mid.z) + half2, 225f, metal, Color.white, false);
                    return true;
                }
                case PropKind.Landmark:
                    return DressLandmark(p, size);
                default: return false;
            }
        }

        /// <summary>The landmarks of the named places (session 15) in their Blender models. False: MapView draws their boxes.</summary>
        private bool DressLandmark(Prop p, Vector3 size)
        {
            float lengthways = size.x >= size.z ? 0f : 90f;
            switch ((LandmarkKind)p.colour)
            {
                case LandmarkKind.ClockTower:
                    return FitProp("ClockTower", p.min, p.max, 0f, new Color(1f, 0.95f, 0.78f), Color.white, true) != null;
                case LandmarkKind.Crane:
                {
                    // Its real size (the jib reaches far out of the mast's box), the jib out over the site (-x, as the box view had it)
                    Vector3 at = new Vector3((p.min.x + p.max.x) * 0.5f, p.min.y, (p.min.z + p.max.z) * 0.5f);
                    GameObject crane = PlaceProp("Crane", at, 0f, new Color(1f, 0.78f, 0.15f), new Color(0.95f, 0.3f, 0.2f), true);
                    if (crane == null) return false;
                    Transform jib = PropKit.Find(crane.transform, "Jib");
                    if (jib != null && jib.position.x > at.x) crane.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                    return true;
                }
                case LandmarkKind.Pylon:
                    return FitProp("SignPylon", p.min, p.max, lengthways, MapView.NeonColours[Mathf.Abs(Mathf.RoundToInt(p.min.x + p.min.z)) % MapView.NeonColours.Length], Color.white, true) != null;
                case LandmarkKind.Arch:
                    return FitProp("GateArch", p.min, p.max, lengthways, new Color(0.9f, 0.25f, 0.22f), new Color(1f, 0.85f, 0.3f), true) != null;
                case LandmarkKind.Obelisk:
                    return FitProp("Obelisk", p.min, p.max, 0f, Color.white, Color.white, true) != null;
                case LandmarkKind.Billboard:
                    return FitProp("Billboard", p.min, p.max, lengthways, new Color(1f, 0.42f, 0.55f), new Color(0.25f, 0.55f, 0.95f), true) != null;
                default: return false;
            }
        }

        /// <summary>The middle of the street line nearest <paramref name="at"/> (on either axis: the grid is square).</summary>
        private static float NearestStreet(float at)
        {
            float best = MapLayout.StreetCenter(0);
            for (int i = 1; i <= MapLayout.Blocks; i++)
                if (Mathf.Abs(MapLayout.StreetCenter(i) - at) < Mathf.Abs(best - at)) best = MapLayout.StreetCenter(i);
            return best;
        }

        private static readonly Dictionary<string, Bounds> _propBounds = new Dictionary<string, Bounds>();

        /// <summary>A Blender prop's bounds in its own frame (x across, y up, z deep), from its meshes; empty when it is missing.</summary>
        private static Bounds PropBounds(string name)
        {
            if (_propBounds.TryGetValue(name, out Bounds b)) return b;
            GameObject prefab = PropKit.Load(name);
            if (prefab == null) return default;
            // In the root's frame at the root's own scale (FitProp scales on top of it)
            Matrix4x4 toRoot = Matrix4x4.Scale(prefab.transform.localScale) * prefab.transform.worldToLocalMatrix;
            bool any = false;
            foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
                Bounds mb = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1f : 1f, (k & 2) == 0 ? -1f : 1f, (k & 4) == 0 ? -1f : 1f));
                    Vector3 c = m.MultiplyPoint3x4(corner);
                    if (any) b.Encapsulate(c);
                    else { b = new Bounds(c, Vector3.zero); any = true; }
                }
            }
            _propBounds[name] = b;
            return b;
        }

        private static Vector3 PropSize(string name) => PropBounds(name).size;

        /// <summary>
        /// A Blender prop stretched to fill an axis-aligned box, turned by <paramref name="yaw"/> (a multiple of 90°; its
        /// front, +z, faces that way), its bottom on the box's floor. Null when the prop is missing.
        /// </summary>
        private GameObject FitProp(string name, Vector3 min, Vector3 max, float yaw, Color paint, Color second, bool seeThrough, bool shadows = true, Transform parent = null)
        {
            Bounds own = PropBounds(name);
            if (own.size.x <= 0f || own.size.y <= 0f || own.size.z <= 0f) return null;
            Vector3 size = max - min;
            bool turned = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > 0.5f;
            Vector3 fit = turned ? new Vector3(size.z, size.y, size.x) : size;
            Vector3 scale = new Vector3(fit.x / own.size.x, fit.y / own.size.y, fit.z / own.size.z);
            Vector3 bottom = new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            GameObject go = PlaceProp(name, bottom, yaw, paint, second, seeThrough, shadows, parent);
            if (go == null) return null;
            go.transform.localScale = Vector3.Scale(go.transform.localScale, scale);
            // Its own bottom centre, not its pivot, onto the box's
            go.transform.position = bottom - turn * Vector3.Scale(new Vector3(own.center.x, own.min.y, own.center.z), scale);
            return go;
        }

        // ------------------------------------------------------------------ street furniture, skyline, sky

        /// <summary>Lights, benches, hydrants, bins and mailboxes on the sidewalks; traffic lights at junctions.</summary>
        public void Streets(MapLayout map)
        {
            float sw = MapLayout.Sidewalk;
            List<CityKit.Piece> small = _kit.sidewalkProps.FindAll(p => p != null && p.size.y < 1.4f);
            for (int j = 0; j < MapLayout.Blocks; j++)
            for (int i = 0; i < MapLayout.Blocks; i++)
            {
                float x0 = MapLayout.BlockMin(i), z0 = MapLayout.BlockMin(j), s = MapLayout.BlockSize;
                MapPlace place = map.PlaceAt(x0 + s * 0.5f, z0 + s * 0.5f);
                if (place != null && (place.kind == PlaceKind.Park || place.kind == PlaceKind.Docks)) continue;
                for (int side = 0; side < 4; side++)
                {
                    // Along each edge of the block, on the sidewalk, every 22 m, clear of the corners
                    for (float a = 9f; a < s - 8f; a += 22f)
                    {
                        Vector3 at, outward;
                        switch (side)
                        {
                            case 0: at = new Vector3(x0 + a, 0.04f, z0 + sw * 0.3f); outward = Vector3.back; break;
                            case 1: at = new Vector3(x0 + a, 0.04f, z0 + s - sw * 0.3f); outward = Vector3.forward; break;
                            case 2: at = new Vector3(x0 + sw * 0.3f, 0.04f, z0 + a); outward = Vector3.left; break;
                            default: at = new Vector3(x0 + s - sw * 0.3f, 0.04f, z0 + a); outward = Vector3.right; break;
                        }
                        if (map.collision.Blocked(at, 0.6f, 2f, 0.1f)) continue;
                        Place(Pick(_kit.streetLights), at, FighterInput.DirectionToYaw(outward), null, false, true);
                        // Half way to the next light: something small
                        Vector3 mid = at + (side < 2 ? Vector3.right : Vector3.forward) * 11f - outward * 0.6f;
                        if (a + 11f < s - 8f && small.Count > 0 && _rng.NextDouble() < 0.55 && !map.collision.Blocked(mid, 0.6f, 1.5f, 0.1f))
                            Place(small[_rng.Next(small.Count)], mid, FighterInput.DirectionToYaw(-outward), null, false, true);
                    }
                }
            }
            // A traffic light on one corner of every junction
            if (_kit.trafficLight == null) return;
            for (int j = 0; j <= MapLayout.Blocks; j++)
            for (int i = 0; i <= MapLayout.Blocks; i++)
            {
                if ((i + j) % 2 == 1) continue;
                float cx = MapLayout.StreetCenter(i), cz = MapLayout.StreetCenter(j);
                Vector3 at = new Vector3(cx + MapLayout.StreetWidth * 0.5f + 0.8f, 0.04f, cz - MapLayout.StreetWidth * 0.5f - 0.8f);
                if (Mathf.Abs(at.x) > MapLayout.Half - 2f || Mathf.Abs(at.z) > MapLayout.Half - 2f) continue;
                if (map.collision.Blocked(at, 0.5f, 2f, 0.1f)) continue;
                Place(_kit.trafficLight, at, 225f, null, false, true);
            }
        }

        /// <summary>Towers beyond the edge walls (out of reach: no shadows) and clouds high over the city.</summary>
        public void Skyline()
        {
            float h = MapLayout.Half;
            List<CityKit.Piece> towers = _kit.tallBuildings.Count > 0 ? _kit.tallBuildings : _kit.buildings;
            // See-through, so the cutaway can fade the ones the camera stands behind near the edges (owner, session 11)
            for (float a = -h - 20f; a < h + 20f; a += 24f)
            {
                Tower(Place(Pick(towers), new Vector3(a, 0f, h + 16f), 180f + FrontYaw, null, true, false));
                Tower(Place(Pick(towers), new Vector3(-h - 16f, 0f, a), 90f + FrontYaw, null, true, false));
                Tower(Place(Pick(towers), new Vector3(h + 16f, 0f, a), 270f + FrontYaw, null, true, false));
            }
            for (int i = 0; i < 14 && _kit.clouds.Count > 0; i++)
            {
                Vector3 at = new Vector3((float)(_rng.NextDouble() * 2 - 1) * h * 1.3f, 95f + (float)_rng.NextDouble() * 50f, (float)(_rng.NextDouble() * 2 - 1) * h * 1.3f);
                GameObject cloud = Place(Pick(_kit.clouds), at, _rng.Next(360), null, false, false);
                if (cloud != null) Clouds.AddRange(cloud.GetComponentsInChildren<Renderer>());
            }
        }

        /// <summary>The clouds' renderers: hidden while the cannon's high view looks down through them.</summary>
        public readonly List<Renderer> Clouds = new List<Renderer>();

        /// <summary>The skyline towers' boxes outside the map, for the cutaway (they are not in the layout).</summary>
        public readonly List<Bounds> SkylineBoxes = new List<Bounds>();

        private void Tower(GameObject go)
        {
            if (go == null) return;
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            SkylineBoxes.Add(b);
        }

        /// <summary>The layer of small dressing, which cameras stop drawing past <see cref="CannonSettings.detailCullDistance"/>.</summary>
        public const int DetailLayer = 9;
        private static readonly float[] CullDistances = new float[32];

        /// <summary>
        /// Small dressing is not drawn further than <paramref name="distance"/> from <paramref name="cam"/> (0: always),
        /// measured along the view (URP has no spherical layer culling: setting it logged a warning every frame, session 11).
        /// </summary>
        public static void CullDetail(Camera cam, float distance)
        {
            if (cam == null) return;
            float d = Mathf.Max(0f, distance);
            if (cam == _culled && d == CullDistances[DetailLayer]) return;
            _culled = cam;
            CullDistances[DetailLayer] = d;
            cam.layerCullDistances = CullDistances;
        }

        private static Camera _culled;

        /// <summary>
        /// Puts every piece smaller than <see cref="CannonSettings.detailMaxSize"/> on <see cref="DetailLayer"/> (the
        /// rest on the default layer), then merges everything placed into static batches (the kit's meshes are
        /// readable for this; culling stays per piece).
        /// </summary>
        public void Batch()
        {
            float small = CannonSettings.Current.detailMaxSize;
            foreach (Transform piece in _root)
            {
                bool any = false;
                Bounds b = default;
                foreach (Renderer r in piece.GetComponentsInChildren<Renderer>(true))
                {
                    if (any) b.Encapsulate(r.bounds);
                    else { b = r.bounds; any = true; }
                }
                int layer = any && Mathf.Max(b.size.x, b.size.y, b.size.z) < small ? DetailLayer : 0;
                foreach (Transform t in piece.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                if (layer == DetailLayer) Detail++;
            }
            StaticBatchingUtility.Combine(_root.gameObject);
        }

        /// <summary>Pieces on the detail layer (after <see cref="Batch"/>).</summary>
        public int Detail { get; private set; }
    }
}
