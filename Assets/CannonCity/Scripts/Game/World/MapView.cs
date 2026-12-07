using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Dresses Map 1's layout (MapLayout, from the simulation) as a stylised toy city: pastel buildings whose walls
    /// get windows, shop fronts and floor lines from the city shader, neon roof trims, asphalt streets with glowing
    /// lane lines, paved blocks, park lawns, animated water, the named places' props, the pier and its 24 cannons.
    /// Every static box goes into <see cref="CityMesh"/>: a few vertex-coloured chunk meshes with one material
    /// (CityToon), so the whole city costs a few dozen draw calls. Box colliders are added only so ragdolls land on
    /// things; the rules never use them (they have their own collision, MapCollision).
    /// Buildings, canopies, tree tops and containers are see-through: the shader cuts a dithered hole round the
    /// followed fighter where they stand in the way (GDD: buildings in the way fade).
    /// </summary>
    public sealed partial class MapView : MonoBehaviour
    {
        private static readonly Color[] BuildingColours =
        {
            new Color(0.98f, 0.80f, 0.62f), new Color(0.72f, 0.86f, 0.98f), new Color(0.98f, 0.70f, 0.72f), new Color(0.78f, 0.93f, 0.75f),
            new Color(1.00f, 0.92f, 0.62f), new Color(0.86f, 0.78f, 0.96f), new Color(0.92f, 0.93f, 0.96f), new Color(0.65f, 0.88f, 0.86f)
        };
        /// <summary>Roof trims and signs, one per building colour (the futuristic look lights them up).</summary>
        internal static readonly Color[] NeonColours =
        {
            new Color(0.15f, 0.95f, 1.00f), new Color(1.00f, 0.30f, 0.80f), new Color(0.55f, 1.00f, 0.30f), new Color(1.00f, 0.58f, 0.18f),
            new Color(0.62f, 0.40f, 1.00f), new Color(1.00f, 0.90f, 0.25f), new Color(1.00f, 0.42f, 0.55f), new Color(0.20f, 1.00f, 0.72f)
        };
        internal static readonly Color[] CarColours =
        {
            new Color(0.93f, 0.27f, 0.27f), new Color(0.25f, 0.55f, 0.95f), new Color(1f, 0.82f, 0.2f), new Color(0.95f, 0.95f, 0.95f),
            new Color(0.3f, 0.75f, 0.4f), new Color(0.55f, 0.35f, 0.8f), new Color(0.2f, 0.2f, 0.24f), new Color(1f, 0.55f, 0.2f)
        };
        private static readonly Color[] ContainerColours =
        {
            new Color(0.85f, 0.25f, 0.2f), new Color(0.2f, 0.5f, 0.85f), new Color(0.95f, 0.65f, 0.15f), new Color(0.25f, 0.65f, 0.4f),
            new Color(0.55f, 0.55f, 0.6f), new Color(0.7f, 0.3f, 0.6f)
        };
        /// <summary>Statues in gold, bronze, teal or marble (session 15: the junctions' monuments are told apart by them).</summary>
        internal static readonly Color[] StatueColours =
        {
            new Color(0.95f, 0.72f, 0.30f), new Color(0.74f, 0.47f, 0.26f), new Color(0.30f, 0.74f, 0.68f), new Color(0.96f, 0.95f, 0.92f)
        };
        /// <summary>Brick, sandstone and stone for the low and garden walls.</summary>
        internal static readonly Color[] WallColours =
        {
            new Color(0.78f, 0.42f, 0.32f), new Color(0.90f, 0.78f, 0.58f), new Color(0.70f, 0.71f, 0.74f)
        };

        private static Material _cityMaterial;
        private CityMesh _city;
        private Transform _static;
        private GameObject _colliders;

        /// <summary>Boxes before the merge and renderers after it (for the probe).</summary>
        public int MergedFrom { get; private set; }
        public int MergedTo { get; private set; }

        public static MapView Build(MapLayout map, Transform parent)
        {
            GameObject go = new GameObject("Map");
            go.transform.SetParent(parent, false);
            MapView v = go.AddComponent<MapView>();
            v.Create(map);
            return v;
        }

        /// <summary>The city material (CityToon); falls back to the toon shader in a project without it.</summary>
        public static Material CityMaterial
        {
            get
            {
                if (_cityMaterial != null) return _cityMaterial;
                Shader s = Shader.Find("CannonCity/City");
                _cityMaterial = s != null ? new Material(s) { name = "City" } : new Material(GreyboxKit.Toon(Color.white)) { name = "City (toon fallback)" };
                return _cityMaterial;
            }
        }

        // Shorthands: plain props, see-through props
        private void Solid(Vector3 min, Vector3 max, Color c, bool shadows = true) => _city.Box(min, max, c, CityKind.Plain, CityKind.Plain, false, shadows);
        private void Clear(Vector3 min, Vector3 max, Color c, bool shadows = true) => _city.Box(min, max, c, CityKind.Plain, CityKind.Plain, true, shadows);
        /// <summary>
        /// The roof ladders (GDD): two steel rails standing a hand's width off the wall and over the roof's edge, rungs
        /// every 0.45 m, merged into the city mesh like every other box.
        /// </summary>
        private void Ladders(MapLayout map)
        {
            Color steel = new Color(0.36f, 0.42f, 0.52f), rung = new Color(0.86f, 0.78f, 0.30f);
            float r = CannonSettings.Current.fighterRadius;
            foreach (Ladder l in map.Ladders)
            {
                Vector3 wd = FighterMotion.WallDir(l.side), along = l.side <= 2 ? Vector3.forward : Vector3.right;
                Vector3 mid = l.foot + wd * (r + 0.02f - 0.14f);
                Vector3 half = new Vector3(Mathf.Abs(wd.x), 0f, Mathf.Abs(wd.z)) * 0.04f;
                foreach (float s in new[] { -0.3f, 0.3f })
                {
                    Vector3 c = mid + along * s;
                    Vector3 t = along * 0.035f;
                    _city.Box(new Vector3(Mathf.Min(c.x - t.x, c.x + t.x) - half.x, l.foot.y, Mathf.Min(c.z - t.z, c.z + t.z) - half.z),
                        new Vector3(Mathf.Max(c.x - t.x, c.x + t.x) + half.x, l.top + 0.95f, Mathf.Max(c.z - t.z, c.z + t.z) + half.z),
                        steel, CityKind.Plain, CityKind.Plain, true, false);
                }
                for (float y = l.foot.y + 0.35f; y < l.top + 0.5f; y += 0.45f)
                {
                    Vector3 a = mid - along * 0.3f - half * 0.6f, b = mid + along * 0.3f + half * 0.6f;
                    _city.Box(new Vector3(Mathf.Min(a.x, b.x), y, Mathf.Min(a.z, b.z)), new Vector3(Mathf.Max(a.x, b.x), y + 0.05f, Mathf.Max(a.z, b.z)),
                        rung, CityKind.Plain, CityKind.Plain, true, false);
                }
            }
        }

        private void Flat(Vector3 min, Vector3 max, Color c, CityKind kind) => _city.Box(min, max, c, kind, kind, false, false, CityMesh.Faces.Top);

        private void Create(MapLayout map)
        {
            _layout = map;
            _static = new GameObject("Static").transform;
            _static.SetParent(transform, false);
            _city = new CityMesh();
            float H = MapLayout.Half;

            // Ground: streets everywhere, then the blocks' own ground on a kerb, and the lane lines
            Flat(new Vector3(-H - 60f, -0.5f, -H), new Vector3(H + 60f, 0f, H + 60f), new Color(0.42f, 0.44f, 0.52f), CityKind.Street);
            for (int j = 0; j < MapLayout.Blocks; j++)
            for (int i = 0; i < MapLayout.Blocks; i++)
            {
                float x0 = MapLayout.BlockMin(i), z0 = MapLayout.BlockMin(j), s = MapLayout.BlockSize;
                MapPlace place = map.PlaceAt(x0 + s * 0.5f, z0 + s * 0.5f);
                Color ground = new Color(0.80f, 0.78f, 0.74f);
                CityKind kind = CityKind.Paving;
                if (place != null)
                    switch (place.kind)
                    {
                        case PlaceKind.Park: ground = new Color(0.48f, 0.80f, 0.40f); kind = CityKind.Grass; break;
                        case PlaceKind.Plaza: ground = new Color(0.95f, 0.86f, 0.70f); break;
                        case PlaceKind.Docks: ground = new Color(0.64f, 0.66f, 0.70f); break;
                        case PlaceKind.CarLot:
                        case PlaceKind.GasStation: ground = new Color(0.46f, 0.48f, 0.55f); kind = CityKind.Street; break;
                        case PlaceKind.Construction: ground = new Color(0.80f, 0.66f, 0.46f); kind = CityKind.Plain; break;
                    }
                // The kerb's edge shows as a thin lit line all round the block
                _city.Box(new Vector3(x0, -0.5f, z0), new Vector3(x0 + s, 0.03f, z0 + s), new Color(0.86f, 0.85f, 0.82f), CityKind.Plain, CityKind.Paving, false, false);
                Flat(new Vector3(x0 + MapLayout.Sidewalk, -0.5f, z0 + MapLayout.Sidewalk), new Vector3(x0 + s - MapLayout.Sidewalk, 0.04f, z0 + s - MapLayout.Sidewalk), ground, kind);
            }
            Color lane = new Color(0.98f, 0.92f, 0.62f);
            for (int k = 0; k <= MapLayout.Blocks; k++)
            {
                float c = MapLayout.StreetCenter(k);
                for (float a = -H + 4f; a < H - 4f; a += 6f)
                {
                    // No lines across the junctions
                    float u = Mathf.Repeat(a + H, MapLayout.BlockSize + MapLayout.StreetWidth);
                    if (u < MapLayout.StreetWidth + 1f || u + 3f > MapLayout.BlockSize + MapLayout.StreetWidth) continue;
                    Flat(new Vector3(c - 0.15f, 0f, a), new Vector3(c + 0.15f, 0.02f, a + 3f), lane, CityKind.Line);
                    Flat(new Vector3(a, 0f, c - 0.15f), new Vector3(a + 3f, 0.02f, c + 0.15f), lane, CityKind.Line);
                }
            }

            Ladders(map);
            Harbour(map);
            EdgeWalls();
            Colliders(map);

            _baseFrom = _city.Boxes;
            _baseTo = _city.Build(_static, CityMaterial);
            _city = null;
            Cannons(map);
            // The city kit's art when it is here (the editor, or a kit that landed before the map was built); the box
            // blockout until it streams in (ArtStream), when the runner calls Dress at a quiet moment
            if (!Dress()) Standins(null);
        }

        private int _baseFrom, _baseTo;
        private Transform _standins;
        private bool _dressTried;

        /// <summary>True once the streamed city kit has landed and the map has not been dressed with it yet.</summary>
        public bool CanDress => !_dressTried && MapDresser.Available;

        /// <summary>
        /// Dresses the map with the city kit (MapDresser): the buildings and props it has art for become their models,
        /// the boxes stay for the rest, the street furniture, power lines, skyline and clouds go up, and everything is
        /// static-batched. Replaces the blockout's stand-ins when they are up (session 16: the kit streams in after the
        /// first download). The kit's random numbers run in the same order as before, so the dressing is the same.
        /// False: no kit yet, or dressed already.
        /// </summary>
        public bool Dress()
        {
            if (!CanDress) return false;
            _dressTried = true;
            MapDresser dress = new MapDresser(transform);
            _dresser = dress;
            Standins(dress);
            dress.Streets(_layout);
            dress.PowerLines(_layout);
            dress.Skyline();
            _cutExtra.Clear();
            foreach (Bounds sb in dress.SkylineBoxes) _cutExtra.Add(new Building { min = sb.min, max = sb.max });
            _large = null;
            Dressed = dress.Placed;
            _clouds = dress.Clouds;
            foreach (Renderer r in _clouds)
                if (r != null) r.enabled = _cloudsShown;
            dress.Batch();
            DetailPieces = dress.Detail;
            // Cars already wrecked this match get their burnt models (they were boxes until now)
            RedrawWrecks();
            return true;
        }

        /// <summary>
        /// The boxes for the buildings and props <paramref name="dress"/> has no art for (all of them, and the box
        /// skyline, without it), in a mesh of their own so the dressing can replace them.
        /// </summary>
        private void Standins(MapDresser dress)
        {
            if (_standins != null)
            {
                // The merged meshes are the view's own: they go with their objects
                foreach (MeshFilter mf in _standins.GetComponentsInChildren<MeshFilter>(true)) GreyboxKit.Kill(mf.sharedMesh);
                GreyboxKit.Kill(_standins.gameObject);
            }
            _standins = new GameObject(dress == null ? "Blockout" : "Undressed").transform;
            _standins.SetParent(_static, false);
            _city = new CityMesh();
            _cutExtra.Clear();
            foreach (Building b in _layout.buildings)
                if (dress == null || !dress.DressBuilding(b)) BuildingBox(b);
            ClearBreakableBoxes();
            for (int i = 0; i < _layout.props.Count; i++)
            {
                if (dress != null && dress.DressProp(_layout.props[i], i)) continue;
                // A crate or barrier without art stands apart from the merged mesh, so it can go when it breaks
                if (MapLayout.Breakable(_layout.props[i].kind)) BreakableBox(i);
                else PropView(_layout.props[i]);
            }
            if (dress == null) Skyline();
            _large = null;
            MergedFrom = _baseFrom + _city.Boxes;
            MergedTo = _baseTo + _city.Build(_standins, CityMaterial);
            _city = null;
        }

        /// <summary>Of those, the small ones on <see cref="MapDresser.DetailLayer"/>.</summary>
        public int DetailPieces { get; private set; }

        private List<Renderer> _clouds;
        private bool _cloudsShown = true;

        /// <summary>Shows or hides the clouds (hidden while the cannon's high view looks down through them).</summary>
        public void ShowClouds(bool on)
        {
            if (on == _cloudsShown) return;
            // Kept without clouds too: a city dressed later (Dress) starts them in the state asked for
            _cloudsShown = on;
            if (_clouds == null) return;
            foreach (Renderer r in _clouds)
                if (r != null) r.enabled = on;
        }

        /// <summary>Kit pieces placed by MapDresser (0: the box blockout, until the streamed kit lands and <see cref="Dress"/> runs).</summary>
        public int Dressed { get; private set; }

        // ------------------------------------------------------------------ cutaway

        private const int MaxCuts = 8;
        private static readonly int CutRectId = Shader.PropertyToID("_CCCutRect");
        private static readonly int CutKeepId = Shader.PropertyToID("_CCCutKeep");
        private static readonly int CutCountId = Shader.PropertyToID("_CCCutCount");
        private MapLayout _layout;
        private readonly Vector4[] _cutRect = new Vector4[MaxCuts], _cutKeep = new Vector4[MaxCuts];
        private readonly Vector3[] _cutSamples = new Vector3[CameraCut.MaxSamples];
        /// <summary>The large buildings that may fade: the layout's, then the skyline's outside the map (view only).</summary>
        private List<Building> _large;
        private readonly List<Building> _cutExtra = new List<Building>();
        private float[] _cut;

        /// <summary>Buildings faded at the moment, wholly or on the way (for the probe).</summary>
        public int CutCount { get; private set; }

        /// <summary>
        /// The cutaway (owner, 2026-12-02: no large buildings between the camera and the player, small ones are fine;
        /// then: not squashed, see-through): every large building in the way of a camera at <paramref name="eye"/>
        /// seeing the fighter at <paramref name="feet"/> and the street round them (<see cref="CameraCut"/>, the rule
        /// fair sight uses too) fades to cutawayOpacity over cutawayFadeSeconds; the rest come back. The shaders drop
        /// that share of the pixels (a dithered screen) of every see-through material inside the building's footprint.
        /// Null feet: nothing fades.
        /// </summary>
        public void Cutaway(Vector3 eye, Vector3? feet, float dt)
        {
            CannonSettings cfg = CannonSettings.Current;
            if (_large == null)
            {
                _large = new List<Building>();
                foreach (Building b in _layout.buildings)
                    if (b.max.y - b.min.y >= cfg.cutawayMinHeight) _large.Add(b);
                _large.AddRange(_cutExtra);
                _cut = new float[_large.Count];
            }
            int samples = feet.HasValue && cfg.cutaway ? CameraCut.Samples(_layout, feet.Value, cfg, _cutSamples) : 0;
            float step = dt / Mathf.Max(0.01f, cfg.cutawayFadeSeconds);
            int n = 0;
            for (int i = 0; i < _large.Count; i++)
            {
                Building b = _large[i];
                bool want = samples > 0 && CameraCut.Cuts(b, eye, _cutSamples, samples, cfg);
                _cut[i] = Mathf.MoveTowards(_cut[i], want ? 1f : 0f, step);
                if (_cut[i] <= 0f || n >= MaxCuts) continue;
                float m = cfg.cutawayMargin;
                _cutRect[n] = new Vector4(b.min.x - m, b.min.z - m, b.max.x + m, b.max.z + m);
                _cutKeep[n] = new Vector4(Mathf.Lerp(1f, cfg.cutawayOpacity, Mathf.SmoothStep(0f, 1f, _cut[i])), 0f, 0f, 0f);
                n++;
            }
            CutCount = n;
            Shader.SetGlobalVectorArray(CutRectId, _cutRect);
            Shader.SetGlobalVectorArray(CutKeepId, _cutKeep);
            Shader.SetGlobalFloat(CutCountId, n);
        }

        private void OnDestroy() => Shader.SetGlobalFloat(CutCountId, 0f);

        private void BuildingBox(Building b)
        {
            Color c = BuildingColours[b.colour % BuildingColours.Length];
            Color neon = NeonColours[b.colour % NeonColours.Length];
            if (b.style == BuildingStyle.CityHall) { c = new Color(0.97f, 0.94f, 0.88f); neon = new Color(1f, 0.85f, 0.35f); }
            if (b.style == BuildingStyle.Unfinished) c = new Color(0.72f, 0.72f, 0.75f);
            bool finished = b.style != BuildingStyle.Unfinished;
            // Walls (windows come from the shader); the lid is hidden under the cap
            _city.Box(b.min, b.max, c, finished ? CityKind.Wall : CityKind.Plain, CityKind.Roof, true, true, CityMesh.Faces.Sides);
            // Roof cap: an overhanging trim that glows in the futuristic look, the roof on top
            Color roof = Color.Lerp(c, new Color(0.55f, 0.58f, 0.68f), 0.45f);
            _city.Box(new Vector3(b.min.x - 0.25f, b.max.y - 0.5f, b.min.z - 0.25f), new Vector3(b.max.x + 0.25f, b.max.y + 0.25f, b.max.z + 0.25f),
                finished ? neon : c * 0.85f, finished ? CityKind.Neon : CityKind.Plain, CityKind.Plain, true, true, CityMesh.Faces.Sides);
            _city.Box(new Vector3(b.min.x - 0.25f, b.max.y - 0.5f, b.min.z - 0.25f), new Vector3(b.max.x + 0.25f, b.max.y + 0.25f, b.max.z + 0.25f),
                roof, CityKind.Roof, CityKind.Roof, true, false, CityMesh.Faces.Top);
            float h = b.max.y;
            if (b.style == BuildingStyle.CityHall)
            {
                Color col = new Color(0.98f, 0.97f, 0.94f);
                for (float x = b.min.x + 3f; x < b.max.x - 2f; x += 4.5f)
                    _city.BoxAt(new Vector3(x, 0f, b.min.z - 1.5f), new Vector3(0.9f, 10f, 0.9f), col, CityKind.Plain, CityKind.Plain, true);
                _city.Box(new Vector3(b.min.x + 1f, 10f, b.min.z - 2.5f), new Vector3(b.max.x - 1f, 11.2f, b.min.z), col, CityKind.Plain, CityKind.Plain, true);
            }
            if (!finished) return;
            // Rooftop clutter: an air-conditioning box and a glowing antenna on some roofs
            if ((b.colour & 1) == 0 && b.max.x - b.min.x > 8f)
            {
                Vector3 mid = new Vector3((b.min.x + b.max.x) * 0.5f, h + 0.25f, (b.min.z + b.max.z) * 0.5f);
                _city.BoxAt(mid + new Vector3(2f, 0f, 0f), new Vector3(2.4f, 1.4f, 1.8f), new Color(0.78f, 0.80f, 0.85f), CityKind.Plain, CityKind.Plain, true);
                _city.BoxAt(mid + new Vector3(-2.5f, 0f, 1.5f), new Vector3(0.18f, 3.2f, 0.18f), new Color(0.6f, 0.62f, 0.68f), CityKind.Plain, CityKind.Plain, true);
                _city.BoxAt(mid + new Vector3(-2.5f, 3.2f, 1.5f), new Vector3(0.4f, 0.4f, 0.4f), neon, CityKind.Neon, CityKind.Neon, true);
            }
        }

        private void PropView(Prop p)
        {
            Vector3 size = p.max - p.min;
            Vector3 bc = new Vector3((p.min.x + p.max.x) * 0.5f, p.min.y, (p.min.z + p.max.z) * 0.5f);
            bool alongX = size.x >= size.z;
            switch (p.kind)
            {
                case PropKind.Sandbags:
                    Solid(p.min, p.max, new Color(0.72f, 0.64f, 0.45f));
                    break;
                case PropKind.Car:
                {
                    Color c = p.colour == MapLayout.PoliceColour ? new Color(0.95f, 0.95f, 0.97f) : CarColours[p.colour % CarColours.Length];
                    if (size.y > 2.2f)
                    {
                        // A truck parked in a lane (session 15): a tall body, a band of windows, wheels
                        Solid(p.min + new Vector3(0f, 0.35f, 0f), new Vector3(p.max.x, p.max.y - 0.1f, p.max.z), c);
                        Vector3 band = alongX ? new Vector3(size.x * 0.9f, 0.6f, size.z + 0.04f) : new Vector3(size.x + 0.04f, 0.6f, size.z * 0.9f);
                        _city.BoxAt(bc + new Vector3(0f, size.y - 1.1f, 0f), band, new Color(0.55f, 0.78f, 0.95f), CityKind.Plain, CityKind.Plain, false, false);
                        for (int k = 0; k < 4; k++)
                        {
                            float fx = (k & 1) == 0 ? -1f : 1f, fz = (k & 2) == 0 ? -1f : 1f;
                            Vector3 off = alongX ? new Vector3(fx * size.x * 0.34f, 0f, fz * size.z * 0.45f) : new Vector3(fx * size.x * 0.45f, 0f, fz * size.z * 0.34f);
                            _city.BoxAt(bc + off, alongX ? new Vector3(0.9f, 0.8f, 0.35f) : new Vector3(0.35f, 0.8f, 0.9f), new Color(0.15f, 0.15f, 0.17f), CityKind.Plain, CityKind.Plain, false, false);
                        }
                        break;
                    }
                    Solid(p.min + new Vector3(0f, 0.3f, 0f), new Vector3(p.max.x, p.min.y + 1.0f, p.max.z), c);
                    Vector3 cab = alongX ? new Vector3(size.x * 0.55f, 0.6f, size.z * 0.9f) : new Vector3(size.x * 0.9f, 0.6f, size.z * 0.55f);
                    _city.BoxAt(bc + new Vector3(0f, 0.95f, 0f), cab, new Color(0.55f, 0.78f, 0.95f), CityKind.Plain, CityKind.Plain, false);
                    Color tyre = new Color(0.15f, 0.15f, 0.17f);
                    for (int k = 0; k < 4; k++)
                    {
                        float fx = (k & 1) == 0 ? -1f : 1f, fz = (k & 2) == 0 ? -1f : 1f;
                        Vector3 off = alongX ? new Vector3(fx * size.x * 0.32f, 0f, fz * size.z * 0.45f) : new Vector3(fx * size.x * 0.45f, 0f, fz * size.z * 0.32f);
                        _city.BoxAt(bc + off, alongX ? new Vector3(0.7f, 0.6f, 0.3f) : new Vector3(0.3f, 0.6f, 0.7f), tyre, CityKind.Plain, CityKind.Plain, false, false);
                    }
                    // Head and tail lights
                    Vector3 lamp = alongX ? new Vector3(0.06f, 0.18f, size.z * 0.7f) : new Vector3(size.x * 0.7f, 0.18f, 0.06f);
                    Vector3 front = alongX ? new Vector3(size.x * 0.5f, 0.55f, 0f) : new Vector3(0f, 0.55f, size.z * 0.5f);
                    _city.BoxAt(bc + front, lamp, new Color(1f, 0.95f, 0.75f), CityKind.Neon, CityKind.Neon, false, false);
                    _city.BoxAt(bc - front, lamp, new Color(1f, 0.25f, 0.25f), CityKind.Neon, CityKind.Neon, false, false);
                    break;
                }
                case PropKind.Dumpster:
                    Solid(p.min, p.max - new Vector3(0f, 0.15f, 0f), p.colour == 0 ? new Color(0.25f, 0.58f, 0.38f) : p.colour == 1 ? new Color(0.3f, 0.42f, 0.75f) : new Color(0.55f, 0.56f, 0.62f));
                    Solid(new Vector3(p.min.x - 0.05f, p.max.y - 0.15f, p.min.z - 0.05f), p.max + new Vector3(0.05f, 0f, 0.05f), new Color(0.18f, 0.2f, 0.24f));
                    break;
                case PropKind.Barrier:
                    Solid(p.min, p.max, new Color(0.88f, 0.88f, 0.86f));
                    _city.Box(new Vector3(p.min.x - 0.02f, p.min.y + 0.55f, p.min.z - 0.02f), new Vector3(p.max.x + 0.02f, p.min.y + 0.75f, p.max.z + 0.02f),
                        new Color(1f, 0.5f, 0.15f), CityKind.Neon, CityKind.Neon, false, false);
                    break;
                case PropKind.Crate:
                {
                    Color c = new Color(0.80f, 0.58f, 0.34f) * (0.85f + 0.05f * p.colour);
                    c.a = 1f;
                    Solid(p.min, p.max, c);
                    break;
                }
                case PropKind.Container:
                {
                    Color c = ContainerColours[p.colour % ContainerColours.Length];
                    Clear(p.min, p.max, c);
                    Color rib = c * 0.8f;
                    rib.a = 1f;
                    float len = alongX ? size.x : size.z;
                    for (float a = 1f; a < len - 0.5f; a += 2f)
                        if (alongX) Clear(new Vector3(p.min.x + a, p.min.y + 0.1f, p.min.z - 0.05f), new Vector3(p.min.x + a + 0.25f, p.max.y - 0.1f, p.max.z + 0.05f), rib, false);
                        else Clear(new Vector3(p.min.x - 0.05f, p.min.y + 0.1f, p.min.z + a), new Vector3(p.max.x + 0.05f, p.max.y - 0.1f, p.min.z + a + 0.25f), rib, false);
                    break;
                }
                case PropKind.Planter:
                    Solid(p.min, p.max, new Color(0.84f, 0.82f, 0.78f));
                    _city.Box(new Vector3(p.min.x + 0.15f, p.max.y, p.min.z + 0.15f), new Vector3(p.max.x - 0.15f, p.max.y + 0.4f, p.max.z - 0.15f),
                        new Color(0.40f, 0.74f, 0.36f), CityKind.Plain, CityKind.Grass, false);
                    break;
                case PropKind.Fountain:
                    Solid(p.min, p.max, new Color(0.90f, 0.88f, 0.84f));
                    _city.Box(new Vector3(p.min.x + 0.4f, p.max.y - 0.2f, p.min.z + 0.4f), new Vector3(p.max.x - 0.4f, p.max.y + 0.02f, p.max.z - 0.4f),
                        new Color(0.40f, 0.72f, 0.98f), CityKind.Water, CityKind.Water, false, false, CityMesh.Faces.Top);
                    _city.BoxAt(bc + new Vector3(0f, size.y, 0f), new Vector3(1f, 2.2f, 1f), new Color(0.90f, 0.88f, 0.84f), CityKind.Plain, CityKind.Plain, false);
                    break;
                case PropKind.Statue:
                {
                    // A figure on a plinth with an arm raised, in gold, bronze, teal or marble: the junctions' monuments
                    // are told apart by it (session 15)
                    Color metal = StatueColours[p.colour % StatueColours.Length];
                    float figure = size.y - 1.4f, body = figure * 0.62f, head = Mathf.Min(size.x, size.z) * 0.24f;
                    _city.BoxAt(bc, new Vector3(size.x, 1.4f, size.z), new Color(0.86f, 0.84f, 0.80f), CityKind.Plain, CityKind.Plain, false);
                    _city.BoxAt(bc + Vector3.up * 1.4f, new Vector3(size.x * 0.4f, body, size.z * 0.3f), metal, CityKind.Plain, CityKind.Plain, false);
                    _city.AddMesh(GreyboxKit.Sphere, Matrix4x4.TRS(bc + Vector3.up * (1.4f + body + head * 0.5f), Quaternion.identity, Vector3.one * head), metal, CityKind.Plain, false);
                    _city.BoxAt(bc + new Vector3(size.x * 0.26f, 1.4f + figure * 0.45f, 0f), new Vector3(size.x * 0.12f, figure * 0.5f, size.z * 0.12f), metal, CityKind.Plain, CityKind.Plain, false);
                    break;
                }
                case PropKind.Tree:
                {
                    Solid(p.min, new Vector3(p.max.x, p.min.y + 2.6f, p.max.z), new Color(0.50f, 0.34f, 0.22f));
                    Matrix4x4 m = Matrix4x4.TRS(bc + new Vector3(0f, 3.6f, 0f), Quaternion.identity, new Vector3(3.4f, 2.8f, 3.4f));
                    _city.AddMesh(GreyboxKit.Sphere, m, new Color(0.36f, 0.74f, 0.34f), CityKind.Plain, true);
                    break;
                }
                case PropKind.Hedge:
                    _city.Box(p.min, p.max, new Color(0.30f, 0.64f, 0.32f), CityKind.Plain, CityKind.Grass, false);
                    break;
                case PropKind.Pond:
                    Solid(p.min - new Vector3(0.4f, 0f, 0.4f), new Vector3(p.max.x + 0.4f, p.min.y + 0.25f, p.max.z + 0.4f), new Color(0.84f, 0.82f, 0.76f), false);
                    Flat(new Vector3(p.min.x, p.min.y, p.min.z), new Vector3(p.max.x, p.min.y + 0.3f, p.max.z), new Color(0.32f, 0.64f, 0.94f), CityKind.Water);
                    break;
                case PropKind.Bandstand:
                case PropKind.Steps:
                    Solid(p.min, p.max, new Color(0.96f, 0.94f, 0.90f));
                    break;
                case PropKind.Stall:
                {
                    Color c = CarColours[p.colour % CarColours.Length];
                    Solid(p.min, new Vector3(p.max.x, p.min.y + 1.1f, p.max.z), new Color(0.78f, 0.58f, 0.38f));
                    Clear(new Vector3(p.min.x - 0.2f, p.max.y - 0.25f, p.min.z - 0.3f), new Vector3(p.max.x + 0.2f, p.max.y, p.max.z + 0.3f), c);
                    break;
                }
                case PropKind.Pump:
                    Solid(p.min, p.max, new Color(0.94f, 0.26f, 0.28f));
                    _city.Box(new Vector3(p.min.x - 0.02f, p.max.y - 0.5f, p.min.z - 0.02f), new Vector3(p.max.x + 0.02f, p.max.y - 0.2f, p.max.z + 0.02f),
                        new Color(0.9f, 0.95f, 1f), CityKind.Neon, CityKind.Neon, false, false);
                    break;
                case PropKind.Canopy:
                    Clear(p.min, p.max, new Color(0.96f, 0.96f, 0.96f));
                    _city.Box(new Vector3(p.min.x - 0.05f, p.min.y, p.min.z - 0.05f), new Vector3(p.max.x + 0.05f, p.min.y + 0.25f, p.max.z + 0.05f),
                        new Color(1f, 0.3f, 0.28f), CityKind.Neon, CityKind.Neon, true, false);
                    break;
                case PropKind.Platform:
                case PropKind.Plank:
                    Solid(p.min, p.max, new Color(0.86f, 0.72f, 0.42f));
                    break;
                case PropKind.Pipes:
                    Solid(p.min, p.max, new Color(0.58f, 0.62f, 0.68f));
                    break;
                case PropKind.Mixer:
                    Solid(p.min, p.max, new Color(0.98f, 0.62f, 0.18f));
                    break;
                case PropKind.Post:
                    Solid(p.min, p.max, new Color(0.62f, 0.64f, 0.70f));
                    _city.BoxAt(new Vector3(bc.x, p.max.y, bc.z), new Vector3(size.x * 1.6f, 0.15f, size.z * 1.6f), new Color(0.85f, 0.95f, 1f), CityKind.Neon, CityKind.Neon, false, false);
                    break;
                case PropKind.Shelter:
                {
                    // A bus shelter: a roof on posts, a glass screen down the middle, a glowing ad at one end
                    Color frame = new Color(0.30f, 0.34f, 0.42f);
                    Clear(new Vector3(p.min.x - 0.1f, p.max.y - 0.15f, p.min.z - 0.1f), new Vector3(p.max.x + 0.1f, p.max.y, p.max.z + 0.1f), frame);
                    Vector3 along = alongX ? Vector3.right : Vector3.forward;
                    float len = alongX ? size.x : size.z;
                    foreach (float s in new[] { -0.5f, 0.5f })
                        _city.BoxAt(bc + along * (s * (len - 0.15f)), new Vector3(0.14f, size.y - 0.15f, 0.14f), frame, CityKind.Plain, CityKind.Plain, true);
                    Vector3 glass = alongX ? new Vector3(size.x - 0.3f, size.y - 0.6f, 0.08f) : new Vector3(0.08f, size.y - 0.6f, size.z - 0.3f);
                    _city.BoxAt(bc + Vector3.up * 0.3f, glass, new Color(0.70f, 0.88f, 0.98f), CityKind.Plain, CityKind.Plain, true, false);
                    Vector3 ad = alongX ? new Vector3(0.1f, size.y - 0.9f, size.z * 0.8f) : new Vector3(size.x * 0.8f, size.y - 0.9f, 0.1f);
                    _city.BoxAt(bc + along * (len * 0.5f - 0.2f) + Vector3.up * 0.5f, ad, NeonColours[p.colour % NeonColours.Length], CityKind.Neon, CityKind.Neon, true, false);
                    _city.BoxAt(bc + Vector3.up * 0.45f, alongX ? new Vector3(size.x * 0.6f, 0.1f, 0.4f) : new Vector3(0.4f, 0.1f, size.z * 0.6f), new Color(0.72f, 0.52f, 0.34f), CityKind.Plain, CityKind.Plain, false, false);
                    break;
                }
                case PropKind.Kiosk:
                {
                    // A newsstand: a pale box, a coloured counter band, a roof with a glowing trim
                    Color c = CarColours[p.colour % CarColours.Length];
                    Solid(p.min, new Vector3(p.max.x, p.max.y - 0.3f, p.max.z), new Color(0.95f, 0.93f, 0.88f));
                    _city.Box(new Vector3(p.min.x - 0.03f, p.min.y + 0.9f, p.min.z - 0.03f), new Vector3(p.max.x + 0.03f, p.min.y + 1.5f, p.max.z + 0.03f), c, CityKind.Plain, CityKind.Plain, false, false);
                    Color roof = c * 0.85f;
                    roof.a = 1f;
                    Clear(new Vector3(p.min.x - 0.3f, p.max.y - 0.3f, p.min.z - 0.3f), new Vector3(p.max.x + 0.3f, p.max.y, p.max.z + 0.3f), roof);
                    _city.Box(new Vector3(p.min.x - 0.32f, p.max.y - 0.28f, p.min.z - 0.32f), new Vector3(p.max.x + 0.32f, p.max.y - 0.14f, p.max.z + 0.32f),
                        NeonColours[p.colour % NeonColours.Length], CityKind.Neon, CityKind.Neon, true, false);
                    break;
                }
                case PropKind.Wall:
                {
                    // Brick, sandstone or stone with a pale cap; a garden wall (2 m) is see-through, a low one is not
                    Color c = WallColours[p.colour % WallColours.Length];
                    if (size.y > 1.5f) Clear(p.min, new Vector3(p.max.x, p.max.y - 0.12f, p.max.z), c);
                    else Solid(p.min, new Vector3(p.max.x, p.max.y - 0.12f, p.max.z), c);
                    _city.Box(new Vector3(p.min.x - 0.05f, p.max.y - 0.12f, p.min.z - 0.05f), p.max + new Vector3(0.05f, 0f, 0.05f), new Color(0.92f, 0.90f, 0.86f), CityKind.Plain, CityKind.Plain, size.y > 1.5f);
                    break;
                }
                case PropKind.Landmark:
                    Landmark(p, bc, size, alongX);
                    break;
                default:
                    Solid(p.min, p.max, Color.grey);
                    break;
            }
        }

        /// <summary>
        /// The named places' landmarks (session 15), in boxes until the city kit has art for them. They stay under
        /// their collision box's top, which flights clear (FlightPath), but for the crane's jib: high over the site, view only.
        /// </summary>
        private void Landmark(Prop p, Vector3 bc, Vector3 size, bool alongX)
        {
            Color white = new Color(0.97f, 0.95f, 0.90f), gold = new Color(1f, 0.78f, 0.24f), dark = new Color(0.22f, 0.24f, 0.30f);
            Vector3 lng = alongX ? Vector3.right : Vector3.forward;
            float len = Mathf.Max(size.x, size.z);
            Color neon = NeonColours[Mathf.Abs(Mathf.RoundToInt(bc.x * 3f + bc.z)) % NeonColours.Length];
            switch ((LandmarkKind)p.colour)
            {
                case LandmarkKind.ClockTower:
                {
                    // A white tower, a lit clock face with hands on each side, a gold cap and spire
                    float top = p.max.y - 2.5f, y0 = top - 4.2f, y1 = top - 0.6f, r = size.x * 0.34f;
                    Clear(p.min, new Vector3(p.max.x, top, p.max.z), white);
                    foreach (Vector3 n in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
                    {
                        Vector3 side = new Vector3(Mathf.Abs(n.z), 0f, Mathf.Abs(n.x)), depth = new Vector3(Mathf.Abs(n.x), 0f, Mathf.Abs(n.z));
                        Vector3 face = new Vector3(bc.x + n.x * size.x * 0.5f, 0f, bc.z + n.z * size.z * 0.5f);
                        _city.BoxAt(face + Vector3.up * y0, side * (r * 2f) + depth * 0.12f + Vector3.up * (y1 - y0), new Color(1f, 0.96f, 0.82f), CityKind.Neon, CityKind.Neon, true, false);
                        Vector3 hub = face + n * 0.08f + Vector3.up * ((y0 + y1) * 0.5f);
                        _city.BoxAt(hub, side * 0.16f + depth * 0.08f + Vector3.up * (r * 0.85f), dark, CityKind.Plain, CityKind.Plain, true, false);
                        _city.BoxAt(hub + side * (r * 0.3f) - Vector3.up * 0.08f, side * (r * 0.6f) + depth * 0.08f + Vector3.up * 0.16f, dark, CityKind.Plain, CityKind.Plain, true, false);
                    }
                    Clear(new Vector3(p.min.x - 0.3f, top, p.min.z - 0.3f), new Vector3(p.max.x + 0.3f, top + 0.6f, p.max.z + 0.3f), gold);
                    _city.BoxAt(new Vector3(bc.x, top + 0.6f, bc.z), new Vector3(size.x * 0.55f, 1.1f, size.z * 0.55f), gold, CityKind.Plain, CityKind.Plain, true);
                    _city.BoxAt(new Vector3(bc.x, top + 1.7f, bc.z), new Vector3(0.35f, p.max.y - top - 1.7f, 0.35f), gold, CityKind.Plain, CityKind.Plain, true, false);
                    break;
                }
                case LandmarkKind.Crane:
                {
                    // A yellow mast with dark bands, the jib out over the site, a counterweight, the cab, a hook on its cable
                    Color yellow = new Color(1f, 0.78f, 0.15f), red = new Color(0.95f, 0.3f, 0.2f);
                    float jy = p.max.y - 1.2f;
                    Clear(p.min, new Vector3(p.max.x, jy, p.max.z), yellow);
                    for (float y = 2f; y < jy - 1f; y += 2.5f)
                        _city.Box(new Vector3(p.min.x - 0.05f, y, p.min.z - 0.05f), new Vector3(p.max.x + 0.05f, y + 0.25f, p.max.z + 0.05f), dark, CityKind.Plain, CityKind.Plain, true, false);
                    Clear(new Vector3(bc.x - 22f, jy, bc.z - 0.6f), new Vector3(bc.x + 7f, p.max.y, bc.z + 0.6f), yellow);
                    Clear(new Vector3(bc.x + 4.5f, jy - 1.6f, bc.z - 1.1f), new Vector3(bc.x + 7f, jy, bc.z + 1.1f), dark);
                    Clear(new Vector3(bc.x - 1.8f, jy - 2.2f, bc.z - 1.3f), new Vector3(bc.x + 1.8f, jy, bc.z + 1.3f), white);
                    _city.Box(new Vector3(bc.x - 15.05f, jy - 12f, bc.z - 0.05f), new Vector3(bc.x - 14.95f, jy, bc.z + 0.05f), dark, CityKind.Plain, CityKind.Plain, true, false);
                    Clear(new Vector3(bc.x - 15.5f, jy - 13f, bc.z - 0.5f), new Vector3(bc.x - 14.5f, jy - 12f, bc.z + 0.5f), red);
                    break;
                }
                case LandmarkKind.Pylon:
                {
                    // A sign on a tall pole, the board lit
                    const float board = 3.4f;
                    _city.BoxAt(bc, new Vector3(0.5f, size.y - board, 0.5f), new Color(0.62f, 0.64f, 0.70f), CityKind.Plain, CityKind.Plain, true);
                    Vector3 b0 = new Vector3(p.min.x, p.max.y - board, p.min.z);
                    Clear(b0, p.max, white);
                    Vector3 inset = new Vector3(alongX ? 0.25f : -0.05f, 0.3f, alongX ? -0.05f : 0.25f);
                    _city.Box(b0 + inset, p.max - inset, neon, CityKind.Neon, CityKind.Neon, true, false);
                    break;
                }
                case LandmarkKind.Arch:
                {
                    // Two red posts (the solid part) and a beam over the lane with a lit sign on it
                    Color red = new Color(0.9f, 0.25f, 0.22f);
                    foreach (float s in new[] { -0.5f, 0.5f })
                        _city.BoxAt(bc + lng * (s * (len - 1f)), new Vector3(1f, p.max.y - 0.8f, 1f), red, CityKind.Plain, CityKind.Plain, true);
                    Vector3 across = alongX ? Vector3.forward : Vector3.right;
                    Vector3 half = lng * (len * 0.5f) + across * 0.45f;
                    Clear(new Vector3(bc.x - Mathf.Abs(half.x), p.max.y - 1.6f, bc.z - Mathf.Abs(half.z)), new Vector3(bc.x + Mathf.Abs(half.x), p.max.y - 0.8f, bc.z + Mathf.Abs(half.z)), red);
                    _city.BoxAt(bc + Vector3.up * (p.max.y - 0.8f), lng * 9f + across * 0.3f + Vector3.up * 0.8f, neon, CityKind.Neon, CityKind.Neon, true, false);
                    break;
                }
                case LandmarkKind.Obelisk:
                    Solid(p.min, new Vector3(p.max.x, p.min.y + 1.2f, p.max.z), new Color(0.86f, 0.84f, 0.80f));
                    _city.BoxAt(bc + Vector3.up * 1.2f, new Vector3(size.x * 0.6f, size.y - 2.6f, size.z * 0.6f), white, CityKind.Plain, CityKind.Plain, true);
                    _city.BoxAt(bc + Vector3.up * (size.y - 1.4f), new Vector3(size.x * 0.4f, 0.8f, size.z * 0.4f), white, CityKind.Plain, CityKind.Plain, true);
                    _city.BoxAt(bc + Vector3.up * (size.y - 0.6f), new Vector3(size.x * 0.2f, 0.6f, size.z * 0.2f), gold, CityKind.Plain, CityKind.Plain, true, false);
                    break;
                case LandmarkKind.Billboard:
                {
                    // A board on two legs over a roof: a lit frame round a picture in stripes
                    const float legs = 1.4f;
                    foreach (float s in new[] { -0.3f, 0.3f })
                        _city.BoxAt(bc + lng * (s * len), new Vector3(0.3f, legs, 0.3f), dark, CityKind.Plain, CityKind.Plain, true);
                    Vector3 b0 = new Vector3(p.min.x, p.min.y + legs, p.min.z);
                    _city.Box(b0, p.max, neon, CityKind.Neon, CityKind.Neon, true, false);
                    Vector3 inset = new Vector3(alongX ? 0.35f : -0.04f, 0.35f, alongX ? -0.04f : 0.35f);
                    Clear(b0 + inset, p.max - inset, white);
                    Vector3 stripe = new Vector3(alongX ? 0.35f : -0.06f, 0f, alongX ? -0.06f : 0.35f);
                    _city.Box(b0 + inset + stripe + Vector3.up * 0.6f, new Vector3(p.max.x, b0.y + 1.4f, p.max.z) - stripe - new Vector3(inset.x, 0f, inset.z),
                        CarColours[1], CityKind.Plain, CityKind.Plain, true, false);
                    break;
                }
                default:
                    Solid(p.min, p.max, Color.grey);
                    break;
            }
        }

        private void Harbour(MapLayout map)
        {
            float H = MapLayout.Half;
            Flat(new Vector3(-H - 200f, -1.2f, MapLayout.PierZ - 200f), new Vector3(H + 200f, -0.35f, -H), new Color(0.26f, 0.58f, 0.90f), CityKind.Water);
            // The quay wall along the city's south edge, a glowing safety line along its top
            Solid(new Vector3(-H, -1.2f, -H - 1.5f), new Vector3(H, 0.05f, -H), new Color(0.74f, 0.72f, 0.68f));
            _city.Box(new Vector3(-H, 0.05f, -H - 0.35f), new Vector3(H, 0.09f, -H - 0.2f), new Color(1f, 0.85f, 0.2f), CityKind.Line, CityKind.Line, false, false, CityMesh.Faces.Top);
            // Pier deck on posts, a rail round it
            Color wood = new Color(0.74f, 0.54f, 0.36f);
            Solid(new Vector3(map.pierMin.x, -0.4f, map.pierMin.y), new Vector3(map.pierMax.x, 0f, map.pierMax.y), wood);
            Solid(new Vector3(-4f, -0.4f, map.pierMax.y), new Vector3(4f, 0f, -H), wood);
            Color rail = new Color(0.96f, 0.96f, 0.94f);
            Solid(new Vector3(map.pierMin.x, 0f, map.pierMin.y), new Vector3(map.pierMax.x, 1.1f, map.pierMin.y + 0.2f), rail, false);
            Solid(new Vector3(map.pierMin.x, 0f, map.pierMin.y), new Vector3(map.pierMin.x + 0.2f, 1.1f, map.pierMax.y), rail, false);
            Solid(new Vector3(map.pierMax.x - 0.2f, 0f, map.pierMin.y), new Vector3(map.pierMax.x, 1.1f, map.pierMax.y), rail, false);
            for (float x = map.pierMin.x + 2f; x < map.pierMax.x; x += 6f)
            {
                _city.BoxAt(new Vector3(x, -1.2f, map.pierMin.y + 0.5f), new Vector3(0.5f, 0.9f, 0.5f), wood, CityKind.Plain, CityKind.Plain, false, false);
                _city.BoxAt(new Vector3(x, -1.2f, map.pierMax.y - 0.5f), new Vector3(0.5f, 0.9f, 0.5f), wood, CityKind.Plain, CityKind.Plain, false, false);
            }
        }

        /// <summary>Tall towers beyond the edge walls, so the city does not stop at a cliff (GDD: tall towers ring the map).</summary>
        private void Skyline()
        {
            float H = MapLayout.Half;
            MatchRandom rng = new MatchRandom(77);
            for (float a = -H - 30f; a < H + 30f; a += 18f)
            {
                for (int side = 0; side < 3; side++)
                {
                    float h = rng.Range(28f, 60f);
                    int ci = rng.Range(0, BuildingColours.Length);
                    Vector3 min = side == 0 ? new Vector3(a, 0f, H + 4f) : side == 1 ? new Vector3(-H - 24f, 0f, a) : new Vector3(H + 4f, 0f, a);
                    Vector3 max = side == 0 ? new Vector3(a + 15f, h, H + 24f) : side == 1 ? new Vector3(-H - 4f, h, a + 15f) : new Vector3(H + 24f, h, a + 15f);
                    // Out of reach, so no shadows: they only frame the city. See-through, so the cutaway can fade them
                    _city.Box(min, max, BuildingColours[ci], CityKind.Wall, CityKind.Roof, true, false);
                    _city.Box(new Vector3(min.x - 0.25f, h - 0.5f, min.z - 0.25f), new Vector3(max.x + 0.25f, h + 0.25f, max.z + 0.25f),
                        NeonColours[ci], CityKind.Neon, CityKind.Roof, true, false);
                    _cutExtra.Add(new Building { min = min, max = max });
                }
            }
        }

        /// <summary>A low concrete barrier along the three land edges (the walls the fighters bump into).</summary>
        private void EdgeWalls()
        {
            float H = MapLayout.Half;
            Color conc = new Color(0.84f, 0.84f, 0.82f);
            Solid(new Vector3(-H, 0f, H - 0.6f), new Vector3(H, 1.1f, H), conc);
            Solid(new Vector3(-H, 0f, -H), new Vector3(-H + 0.6f, 1.1f, H), conc);
            Solid(new Vector3(H - 0.6f, 0f, -H), new Vector3(H, 1.1f, H), conc);
        }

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

        /// <summary>One cannon's moving parts and its mood (owner, 2026-12-01: livelier cannons at the start).</summary>
        private sealed class CannonLook
        {
            public Transform root, carriage, pivot, recoil, fuse, flag;
            public Quaternion aim;
            /// <summary>Its fighter aimed it, or sits loaded in it, until these times.</summary>
            public float aimedUntil, loadedUntil;
            /// <summary>How close a loaded cannon is to firing (0..1): it rumbles harder.</summary>
            public float load;
            public bool wasLoaded;
            /// <summary>The kick of a shot and the hop of a fighter climbing in, both easing back to 0.</summary>
            public float kick, hop;
            public float nextPuff;
            /// <summary>How far along the barrel (recoil frame, m) the muzzle is.</summary>
            public float muzzle;
        }

        /// <summary>Barrel paint per seat, so the row reads as a festive line of toy cannons.</summary>
        private static readonly Color[] CannonPaint =
        {
            new Color(0.93f, 0.26f, 0.28f), new Color(0.25f, 0.52f, 0.96f), new Color(1f, 0.78f, 0.2f),
            new Color(0.3f, 0.78f, 0.42f), new Color(0.62f, 0.38f, 0.92f), new Color(1f, 0.52f, 0.18f)
        };

        private CannonLook[] _cannons;

        /// <summary>
        /// One big toy cannon per seat on the pier (GDD): a painted barrel that turns to its fighter's aim, a pennant,
        /// and a fuse that fizzes while someone sits in it. Empty cannons nod and sway in a ripple down the row; a
        /// loaded one rumbles harder as its shot nears; a shot kicks the barrel back and squashes the carriage.
        /// </summary>
        private void Cannons(MapLayout map)
        {
            Transform root = new GameObject("Cannons").transform;
            root.SetParent(transform, false);
            Material wood = GreyboxKit.Toon(new Color(0.72f, 0.42f, 0.22f));
            Material iron = GreyboxKit.Toon(new Color(0.24f, 0.26f, 0.34f));
            Material gold = GreyboxKit.Toon(new Color(1f, 0.78f, 0.24f), 0.4f);
            Material white = GreyboxKit.Toon(new Color(0.97f, 0.96f, 0.92f));
            Material fuse = GreyboxKit.Toon(new Color(1f, 0.55f, 0.15f), 2.5f);
            Material[] paint = new Material[CannonPaint.Length];
            for (int i = 0; i < paint.Length; i++) paint[i] = GreyboxKit.Toon(CannonPaint[i]);
            Mesh barrel = GreyboxKit.LatheY("Barrel", new[] { new Vector2(0.55f, 0f), new Vector2(0.52f, 1.6f), new Vector2(0.42f, 2.6f), new Vector2(0.5f, 2.75f), new Vector2(0.5f, 2.9f), new Vector2(0.32f, 2.9f), new Vector2(0.3f, 0.4f) }, 14);
            _cannons = new CannonLook[map.cannons.Length];
            for (int k = 0; k < map.cannons.Length; k++)
            {
                CannonLook look = new CannonLook();
                Transform c = new GameObject("Cannon " + k).transform;
                c.SetParent(root, false);
                c.position = map.cannons[k];
                look.root = c;
                // The carriage and wheels squash on a shot (a child of their own, so the barrel is never sheared)
                Transform carriage = new GameObject("Carriage").transform;
                carriage.SetParent(c, false);
                look.carriage = carriage;
                // The Blender cannon (owner, 2026-12-01: a proper cannon) when it is there: its carriage and barrel
                // go onto the moving parts below; else the toy one of boxes
                GameObject model = PropKit.Spawn("Cannon", c, CannonPaint[k % CannonPaint.Length], new Color(0.97f, 0.96f, 0.92f));
                Transform modelCarriage = model != null ? PropKit.Find(model.transform, "Carriage") : null;
                Transform modelBarrel = model != null ? PropKit.Find(model.transform, "Barrel") : null;
                if (modelCarriage != null) modelCarriage.SetParent(carriage, false);
                else
                {
                    GreyboxKit.Box(carriage, "Bed", new Vector3(0f, 0.45f, 0f), new Vector3(1.5f, 0.6f, 2.1f), Quaternion.identity, wood);
                    GreyboxKit.Box(carriage, "Trim", new Vector3(0f, 0.76f, 0f), new Vector3(1.56f, 0.08f, 2.16f), Quaternion.identity, paint[k % paint.Length]);
                    foreach (float x in new[] { -0.85f, 0.85f })
                    foreach (float z in new[] { -0.6f, 0.6f })
                    {
                        GreyboxKit.Box(carriage, "Wheel", new Vector3(x, 0.4f, z), new Vector3(0.15f, 0.8f, 0.8f), Quaternion.identity, iron);
                        GreyboxKit.Box(carriage, "Hub", new Vector3(x * 1.06f, 0.4f, z), new Vector3(0.06f, 0.26f, 0.26f), Quaternion.identity, gold);
                    }
                }
                // A pennant on a pole at the back corner, waving
                GreyboxKit.Box(carriage, "Pole", new Vector3(-0.7f, 1.6f, -0.95f), new Vector3(0.06f, 2.3f, 0.06f), Quaternion.identity, white);
                Transform flag = new GameObject("Flag").transform;
                flag.SetParent(carriage, false);
                flag.localPosition = new Vector3(-0.7f, 2.55f, -0.95f);
                GreyboxKit.Box(flag, "Cloth", new Vector3(0f, 0f, -0.42f), new Vector3(0.03f, 0.42f, 0.8f), Quaternion.identity, paint[(k + 3) % paint.Length]);
                look.flag = flag;

                Transform pivot = new GameObject("Pivot").transform;
                pivot.SetParent(c, false);
                pivot.localPosition = new Vector3(0f, 1.0f, 0f);
                Transform recoil = new GameObject("Recoil").transform;
                recoil.SetParent(pivot, false);
                look.muzzle = 3.1f;
                Vector3 fuseAt = new Vector3(0f, 0.5f, 0.2f);
                if (modelBarrel != null)
                {
                    // The model's barrel turns about its trunnions, which sit at the pivot
                    modelBarrel.SetParent(recoil, false);
                    modelBarrel.localPosition = Vector3.zero;
                    modelBarrel.localRotation = Quaternion.identity;
                    Transform tip = PropKit.Find(modelBarrel, "Muzzle"), vent = PropKit.Find(modelBarrel, "FuseTip");
                    if (tip != null) look.muzzle = recoil.InverseTransformPoint(tip.position).z + 0.15f;
                    if (vent != null) fuseAt = recoil.InverseTransformPoint(vent.position) + Vector3.up * 0.06f;
                }
                else
                {
                    GameObject b = GreyboxKit.MeshObject(recoil, "Barrel", barrel, paint[k % paint.Length]);
                    b.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    GreyboxKit.Box(recoil, "Ring", new Vector3(0f, 0f, 2.75f), new Vector3(1.05f, 1.05f, 0.18f), Quaternion.identity, gold);
                    GreyboxKit.Box(recoil, "Band", new Vector3(0f, 0f, 1.3f), new Vector3(1.1f, 1.1f, 0.16f), Quaternion.identity, white);
                    GreyboxKit.Box(recoil, "Breech", new Vector3(0f, 0f, -0.05f), new Vector3(0.8f, 0.8f, 0.2f), Quaternion.identity, iron);
                }
                if (model != null) GreyboxKit.Kill(model);
                GameObject spark = GreyboxKit.MeshObject(recoil, "Fuse", GreyboxKit.Sphere, fuse);
                spark.transform.localPosition = fuseAt;
                spark.transform.localScale = Vector3.one * 0.2f;
                spark.SetActive(false);
                look.fuse = spark.transform;
                look.recoil = recoil;
                look.pivot = pivot;
                pivot.localRotation = Quaternion.Euler(-40f, 0f, 0f);
                look.aim = pivot.rotation;
                _cannons[k] = look;
            }
        }

        /// <summary>Points a cannon's barrel at an aim point (heading and a lob that rises with distance).</summary>
        public void AimCannon(int index, Vector3 target)
        {
            if (_cannons == null || index < 0 || index >= _cannons.Length) return;
            CannonLook c = _cannons[index];
            Vector3 d = target - c.pivot.position;
            float dist = new Vector2(d.x, d.z).magnitude;
            float pitch = Mathf.Lerp(-30f, -55f, Mathf.Clamp01(dist / 400f));
            c.aim = Quaternion.Euler(pitch, FighterInput.DirectionToYaw(d), 0f);
            c.aimedUntil = Time.time + 0.25f;
        }

        /// <summary>A fighter sits in this cannon; <paramref name="urgency"/> 0..1 is how close its shot is (it rumbles harder).</summary>
        public void LoadCannon(int index, float urgency)
        {
            if (_cannons == null || index < 0 || index >= _cannons.Length) return;
            CannonLook c = _cannons[index];
            c.loadedUntil = Time.time + 0.25f;
            c.load = Mathf.Clamp01(urgency);
        }

        /// <summary>A cannon fires: the barrel kicks back, the carriage squashes, smoke, a flash and confetti from the muzzle.</summary>
        public void FireCannon(int index)
        {
            if (_cannons == null || index < 0 || index >= _cannons.Length) return;
            CannonLook c = _cannons[index];
            c.kick = 1f;
            c.loadedUntil = 0f;
            Vector3 muzzle = c.recoil.TransformPoint(new Vector3(0f, 0f, c.muzzle));
            Vector3 along = c.pivot.forward;
            RushVfx.Spawn(RushVfxId.MuzzleFlash, muzzle, 6f, 0.35f);
            RushVfx.Spawn(RushVfxId.Confetti, muzzle + along * 1.5f, 0.9f, 2.5f);
            // The cartoon blast (Blender effect meshes): a star of fire, rings and a rolling cloud of smoke
            if (CartoonFx.Available) CartoonFx.CannonBlast(muzzle, along, c.root.position);
            else
            {
                RushVfx.Spawn(RushVfxId.Explosion, muzzle + along * 0.6f, 0.45f, 2f);
                RushVfx.Spawn(RushVfxId.Dust, c.root.position, 1.6f, 1.2f);
            }
        }

        /// <summary>Every frame: the cannons' idle ripple, the loaded rumble and fuse, the kick of a shot, the pennants.</summary>
        public void AnimateCannons(float dt, Vector3 focus)
        {
            if (_cannons == null) return;
            float t = Time.time;
            for (int k = 0; k < _cannons.Length; k++)
            {
                CannonLook c = _cannons[k];
                bool aimed = t < c.aimedUntil, loaded = t < c.loadedUntil;
                if (loaded && !c.wasLoaded)
                {
                    // A fighter climbs in: a hop and a puff
                    c.hop = 1f;
                    if ((c.root.position - focus).sqrMagnitude < 60f * 60f) RushVfx.Spawn(RushVfxId.Dust, c.root.position + Vector3.up * 2.2f, 0.8f, 1f);
                }
                c.wasLoaded = loaded;

                // Empty: a slow nod and sway, each cannon a beat behind its neighbour, so the row ripples like a crowd
                float w = t * 1.7f - k * 0.5f;
                Quaternion idle = Quaternion.Euler(-40f + Mathf.Sin(w) * 7f, Mathf.Sin(w * 0.45f + k * 1.3f) * 16f, 0f);
                Quaternion want = aimed ? c.aim : idle;
                c.pivot.rotation = Quaternion.Slerp(c.pivot.rotation, want, 1f - Mathf.Exp(-dt * (aimed ? 10f : 2.5f)));

                // Loaded: a rumble that grows as the shot nears; a shot: the barrel slams back and springs home
                float rumble = loaded ? (0.25f + 1.2f * c.load * c.load) * 0.035f : 0f;
                Vector3 shake = rumble > 0f
                    ? new Vector3(Mathf.PerlinNoise(t * 31f, k) - 0.5f, Mathf.PerlinNoise(k, t * 29f) - 0.5f, 0f) * (2f * rumble)
                    : Vector3.zero;
                float back = -0.85f * c.kick + 0.12f * Mathf.Sin(c.kick * Mathf.PI * 3f) * c.kick;
                c.recoil.localPosition = shake + new Vector3(0f, 0f, back);
                c.kick = Mathf.MoveTowards(c.kick, 0f, dt * 2f);

                // The carriage squashes on a shot and on a fighter climbing in, and breathes while it waits
                float squash = c.kick * c.kick * 0.28f + Mathf.Sin(c.hop * Mathf.PI) * 0.12f;
                float breathe = loaded ? Mathf.Abs(shake.x) * 0.6f : Mathf.Sin(w * 2f) * 0.025f;
                c.carriage.localScale = new Vector3(1f + squash * 0.6f, 1f - squash + breathe, 1f + squash * 0.3f);
                c.pivot.localPosition = new Vector3(0f, 1.0f - squash * 0.35f + breathe * 0.5f, 0f);
                c.hop = Mathf.MoveTowards(c.hop, 0f, dt * 3f);

                // The fuse fizzes while loaded
                if (c.fuse.gameObject.activeSelf != loaded) c.fuse.gameObject.SetActive(loaded);
                if (loaded) c.fuse.localScale = Vector3.one * (0.16f + 0.1f * Mathf.PerlinNoise(t * 20f, k * 3f));
                c.flag.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 4.5f + k * 0.8f) * 28f, Mathf.Sin(t * 7f + k) * 4f);

                // Sparks from the fuse and the odd smoke ring from an empty muzzle, near the camera only
                if (t < c.nextPuff || (c.root.position - focus).sqrMagnitude > 45f * 45f) continue;
                if (loaded)
                {
                    RushVfx.Spawn(RushVfxId.Spark, c.fuse.position, 0.5f + c.load * 0.5f, 0.35f);
                    c.nextPuff = t + Mathf.Lerp(0.22f, 0.08f, c.load);
                }
                else
                {
                    RushVfx.Spawn(RushVfxId.Dust, c.recoil.TransformPoint(new Vector3(0f, 0f, 3f)), 0.3f, 1.2f);
                    c.nextPuff = t + Random.Range(2.5f, 6f);
                }
            }
        }
    }
}
