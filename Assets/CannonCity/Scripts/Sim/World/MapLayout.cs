using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    public enum PlaceKind : byte { Street, Block, Plaza, Docks, CarLot, GasStation, Construction, Park, Market, RooftopRow, Pier }

    /// <summary>A named area of the map: the cannon's landing ring names it, loot there rolls better.</summary>
    public sealed class MapPlace
    {
        public string name;
        public PlaceKind kind;
        public Vector2 min, max;
        /// <summary>Loot quality: 0 ordinary, 1 a named place, 2 City Hall Plaza.</summary>
        public int tier;

        public bool Contains(float x, float z) => x >= min.x && x <= max.x && z >= min.y && z <= max.y;
        public Vector2 Center => (min + max) * 0.5f;
    }

    public enum BuildingStyle : byte { Tower, Shop, House, CityHall, Warehouse, Unfinished }

    public struct Building
    {
        public Vector3 min, max;
        public BuildingStyle style;
        public byte colour;
    }

    /// <summary>Things on the street and in the places, for the view to dress. Each is also a solid (or a few).</summary>
    public enum PropKind : byte
    {
        Car, Dumpster, Barrier, Crate, Container, Planter, Fountain, Statue, Tree, Hedge, Pond, Bandstand, Stall, Pump,
        Canopy, Platform, Pipes, Mixer, Plank, Steps, Post,
        // Session 15's layout pass: a bus shelter (soft cover: hides, stops no bullets), a newsstand, a low wall, and
        // a landmark (its colour byte says which, LandmarkKind)
        Shelter, Kiosk, Wall, Landmark,
        // Session 19: a police checkpoint's sandbag wall (cover a little over waist height)
        Sandbags
    }

    /// <summary>What a <see cref="PropKind.Landmark"/> is (kept in its colour byte).</summary>
    public enum LandmarkKind : byte { ClockTower, Crane, Pylon, Arch, Obelisk, Billboard }

    public struct Prop
    {
        public PropKind kind;
        public Vector3 min, max;
        public byte colour;
    }

    public struct LootSpot
    {
        public Vector3 position;
        public byte tier;
    }

    /// <summary>
    /// Map 1, Downtown (GDD): a 5 x 5 grid of 70 m blocks with 20 m streets, the harbour and the cannon pier along
    /// the south edge, eight named places, about 250 loot spots. Generated in code from a fixed seed, so the
    /// authority and every client build the same city without loading anything; the view dresses it (MapView).
    /// M1's blockout: solid buildings, fights outdoors only, roofs reached by landing or by crate stairs. x is east,
    /// z is north, the street level is y = 0. Session 15's layout pass (MapLayout.Shooter.cs) reworks the blocks and
    /// streets by shooter level-design rules; <see cref="CannonSettings.shooterLayout"/> off builds the city before it.
    /// </summary>
    public sealed partial class MapLayout
    {
        public const int Blocks = 5;
        public const float BlockSize = 70f;
        public const float StreetWidth = 20f;
        public const float Sidewalk = 3f;
        public const float Half = (Blocks * BlockSize + (Blocks + 1) * StreetWidth) * 0.5f; // 235 m
        public const int CannonCount = 24;
        public const float CannonSpacing = 4f;
        public const float PierZ = -250f;
        private const ulong LayoutSeed = 0xC4A110C17UL;

        public readonly List<Building> buildings = new List<Building>();
        public readonly List<Prop> props = new List<Prop>();
        public readonly List<LootSpot> lootSpots = new List<LootSpot>();
        public readonly List<MapPlace> places = new List<MapPlace>();
        public readonly Vector3[] cannons = new Vector3[CannonCount];
        public Vector2 pierMin, pierMax;
        public readonly MapCollision collision = new MapCollision();
        public NavGrid nav;

        private MatchRandom _rng = new MatchRandom(LayoutSeed);

        /// <summary>Built with session 15's layout pass (<see cref="CannonSettings.shooterLayout"/>).</summary>
        public readonly bool shooter;

        private static MapLayout _map1;

        /// <summary>Map 1, built on first use and shared (it never changes during a match).</summary>
        public static MapLayout Map1 => _map1 ?? (_map1 = new MapLayout(CannonSettings.Current.shooterLayout));

        /// <summary>A Map 1 of its own, with or without the layout pass (the probe compares the two).</summary>
        public static MapLayout Make(bool shooterLayout) => new MapLayout(shooterLayout);

        public static float BlockMin(int i) => -Half + StreetWidth + i * (BlockSize + StreetWidth);
        public static float StreetCenter(int i) => -Half + StreetWidth * 0.5f + i * (BlockSize + StreetWidth);

        private MapLayout(bool shooterLayout)
        {
            shooter = shooterLayout;
            BuildEdges();
            BuildPier();
            for (int j = 0; j < Blocks; j++)
            for (int i = 0; i < Blocks; i++)
            {
                // Each block draws from its own numbers in the new layout, so changing one leaves the rest alone
                if (shooter) _rng = BlockRandom(i, j);
                BuildBlock(i, j);
            }
            if (shooter) ShooterStreets();
            else BuildStreets();
            if (shooter) NarrowGaps = CloseNarrowGaps();
            collision.Build(-Half - 10f, PierZ - 30f, Half + 10f, Half + 10f);
            if (shooter) ClearSpots();
            nav = new NavGrid(collision, -Half, -Half, Half, Half, 2f, CannonSettings.Current.stepHeight);
            BuildLadders();
        }

        /// <summary>The roof ladders (they live with the collision, which the motor climbs them by).</summary>
        public List<Ladder> Ladders => collision.ladders;

        /// <summary>
        /// Roof ladders (GDD: low buildings with ladders up to flat roofs, sniper perches but exposed): on up to
        /// <see cref="CannonSettings.roofLadders"/> houses, shops and warehouses of a climbable height, in the middle of a
        /// wall with open street at its foot and room to stand on the roof above it. Drawn from their own random
        /// numbers, so the rest of the city stays as it was.
        /// </summary>
        private void BuildLadders()
        {
            CannonSettings cfg = CannonSettings.Current;
            if (cfg.roofLadders <= 0) return;
            float r = cfg.fighterRadius;
            MatchRandom rng = new MatchRandom(LayoutSeed ^ 0x1ADDE5UL);
            int[] order = new int[buildings.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            for (int i = order.Length - 1; i > 0; i--)
            {
                int k = rng.Range(0, i + 1);
                (order[i], order[k]) = (order[k], order[i]);
            }
            foreach (int bi in order)
            {
                if (collision.ladders.Count >= cfg.roofLadders) break;
                Building b = buildings[bi];
                float h = b.max.y;
                if (h < cfg.ladderHeights.x || h > cfg.ladderHeights.y) continue;
                if (b.style != BuildingStyle.House && b.style != BuildingStyle.Shop && b.style != BuildingStyle.Warehouse) continue;
                int first = rng.Range(0, 4);
                for (int s = 0; s < 4; s++)
                {
                    byte side = (byte)((first + s) % 4 + 1);
                    if (LadderFits(b, side, r, out Ladder l))
                    {
                        collision.ladders.Add(l);
                        break;
                    }
                }
            }
        }

        /// <summary>A ladder up the middle of one wall of <paramref name="b"/> (<paramref name="side"/>: the wall from the climber, as FighterMotion.wall) if its foot and the roof above are open.</summary>
        private bool LadderFits(Building b, byte side, float r, out Ladder l)
        {
            Vector3 c = (b.min + b.max) * 0.5f, wd = FighterMotion.WallDir(side);
            float gap = r + 0.02f;
            Vector3 foot;
            switch (side)
            {
                case 1: foot = new Vector3(b.min.x - gap, 0f, c.z); break;
                case 2: foot = new Vector3(b.max.x + gap, 0f, c.z); break;
                case 3: foot = new Vector3(c.x, 0f, b.min.z - gap); break;
                default: foot = new Vector3(c.x, 0f, b.max.z + gap); break;
            }
            float step = CannonSettings.Current.stepHeight;
            foot.y = collision.GroundHeight(foot.x, foot.z, r * 0.6f, 1f);
            Vector3 roof = foot + wd * (r * 2f + 0.3f);
            roof.y = b.max.y;
            l = new Ladder
            {
                foot = foot, side = side, top = b.max.y, roof = roof,
                roofMin = new Vector2(b.min.x, b.min.z), roofMax = new Vector2(b.max.x, b.max.z)
            };
            // A wall long enough, open ground at the foot and a step back from it, on the city's land
            float wall = side <= 2 ? b.max.z - b.min.z : b.max.x - b.min.x;
            if (wall < 4f || foot.y > 0.5f || Mathf.Abs(foot.x) > Half - 4f || Mathf.Abs(foot.z) > Half - 4f) return false;
            if (collision.Blocked(foot, r, 2f, step) || collision.Blocked(foot - wd * 1.4f, r, 2f, step)) return false;
            // Room to stand on the roof just past the edge, and the roof is this building's
            Vector3 on = foot + wd * (r * 2f + 0.45f);
            on.y = b.max.y;
            if (collision.GroundHeight(on.x, on.z, r * 0.6f, b.max.y + 0.1f) < b.max.y - 0.05f) return false;
            return !collision.Blocked(on, r, 1.7f, 0.05f);
        }

        /// <summary>The named place at a point, or null on an ordinary block or street.</summary>
        public MapPlace PlaceAt(float x, float z)
        {
            for (int i = 0; i < places.Count; i++)
                if (places[i].Contains(x, z)) return places[i];
            return null;
        }

        /// <summary>What the cannon's landing ring says over a point.</summary>
        public string PlaceName(float x, float z)
        {
            MapPlace p = PlaceAt(x, z);
            if (p != null) return p.name;
            return OnStreet(x, z) ? "STREETS" : "DOWNTOWN";
        }

        public static bool OnStreet(float x, float z)
        {
            float u = Mathf.Repeat(x + Half, BlockSize + StreetWidth), v = Mathf.Repeat(z + Half, BlockSize + StreetWidth);
            return u < StreetWidth || v < StreetWidth;
        }

        /// <summary>Keeps a landing or zone point on the city's land, off the harbour and away from the edge walls.</summary>
        public static Vector2 ClampToLand(Vector2 p, float margin = 6f)
        {
            float m = Half - margin;
            return new Vector2(Mathf.Clamp(p.x, -m, m), Mathf.Clamp(p.y, -m, m));
        }

        // ------------------------------------------------------------------ edges and pier

        private void BuildEdges()
        {
            const float h = 30f, t = 2f;
            SolidFlags wall = SolidFlags.Move | SolidFlags.Shots | SolidFlags.Sight | SolidFlags.Unseen;
            collision.Add(new Solid(new Vector3(-Half - t, 0f, -Half - t), new Vector3(Half + t, h, -Half), wall));
            collision.Add(new Solid(new Vector3(-Half - t, 0f, Half), new Vector3(Half + t, h, Half + t), wall));
            collision.Add(new Solid(new Vector3(-Half - t, 0f, -Half), new Vector3(-Half, h, Half), wall));
            collision.Add(new Solid(new Vector3(Half, 0f, -Half), new Vector3(Half + t, h, Half), wall));
        }

        private void BuildPier()
        {
            pierMin = new Vector2(-(CannonCount * CannonSpacing) * 0.5f - 8f, PierZ - 18f);
            pierMax = new Vector2(-pierMin.x, PierZ + 4f);
            const float h = 4f, t = 1f;
            SolidFlags wall = SolidFlags.Move | SolidFlags.Shots;
            collision.Add(new Solid(new Vector3(pierMin.x - t, 0f, pierMin.y - t), new Vector3(pierMax.x + t, h, pierMin.y), wall));
            collision.Add(new Solid(new Vector3(pierMin.x - t, 0f, pierMax.y), new Vector3(pierMax.x + t, h, pierMax.y + t), wall));
            collision.Add(new Solid(new Vector3(pierMin.x - t, 0f, pierMin.y), new Vector3(pierMin.x, h, pierMax.y), wall));
            collision.Add(new Solid(new Vector3(pierMax.x, 0f, pierMin.y), new Vector3(pierMax.x + t, h, pierMax.y), wall));
            for (int k = 0; k < CannonCount; k++)
            {
                float x = (k - (CannonCount - 1) * 0.5f) * CannonSpacing;
                cannons[k] = new Vector3(x, 0f, PierZ);
                collision.Add(Solid.FromCenter(cannons[k], new Vector3(1.6f, 1.8f, 2.2f), SolidFlags.Move | SolidFlags.Shots));
            }
            places.Add(new MapPlace { name = "CANNON PIER", kind = PlaceKind.Pier, min = pierMin, max = pierMax });
        }

        // ------------------------------------------------------------------ blocks

        private void BuildBlock(int i, int j)
        {
            float x0 = BlockMin(i), z0 = BlockMin(j);
            Vector2 min = new Vector2(x0, z0), max = new Vector2(x0 + BlockSize, z0 + BlockSize);
            switch (i * 10 + j)
            {
                case 22: Plaza(min, max); return;
                case 20: Docks(min, max); return;
                case 0: CarLot(min, max); return;
                case 42: GasStation(min, max); return;
                case 3: Construction(min, max); return;
                case 33: Park(min, max); return;
                case 12: Market(min, max); return;
                case 24: RooftopRow(min, max); return;
            }
            int ring = Mathf.Max(Mathf.Abs(i - 2), Mathf.Abs(j - 2));
            if (shooter) ShooterBlock(min, max, ring, i * Blocks + j);
            else RegularBlock(min, max, ring);
        }

        private MapPlace AddPlace(string name, PlaceKind kind, Vector2 min, Vector2 max, int tier)
        {
            MapPlace p = new MapPlace { name = name, kind = kind, min = min, max = max, tier = tier };
            places.Add(p);
            return p;
        }

        private void AddBuilding(float x0, float z0, float x1, float z1, float height, BuildingStyle style)
        {
            Building b = new Building
            {
                min = new Vector3(x0, 0f, z0),
                max = new Vector3(x1, height, z1),
                style = style,
                colour = (byte)_rng.Range(0, 8)
            };
            buildings.Add(b);
            collision.Add(new Solid(b.min, b.max, SolidFlags.Solid | SolidFlags.Building));
        }

        private void AddProp(PropKind kind, Vector3 min, Vector3 max, SolidFlags flags, byte colour = 0)
        {
            props.Add(new Prop { kind = kind, min = min, max = max, colour = colour });
            _propSolid.Add(flags != SolidFlags.None ? collision.Add(new Solid(min, max, flags)) : -1);
        }

        /// <summary>Each prop's solid in <see cref="collision"/>, or -1 (for the narrow-gap pass).</summary>
        private readonly List<int> _propSolid = new List<int>();

        /// <summary>A prop's solid in <see cref="collision"/>, or -1.</summary>
        public int PropSolid(int prop) => prop >= 0 && prop < _propSolid.Count ? _propSolid[prop] : -1;

        private List<int> _carProps, _breakProps;

        /// <summary>Whether a kind of prop can be shot to bits (session 19: crates and road barriers).</summary>
        /// <summary>A <see cref="PropKind.Car"/> with this colour byte is a police car (a checkpoint's; session 19).</summary>
        public const byte PoliceColour = 8;

        public static bool Breakable(PropKind k) => k == PropKind.Crate || k == PropKind.Barrier;

        /// <summary>The crates and barriers with a solid, as indices into <see cref="props"/>; Broke events count in this list.</summary>
        public List<int> BreakableProps
        {
            get
            {
                if (_breakProps != null) return _breakProps;
                _breakProps = new List<int>();
                for (int i = 0; i < props.Count; i++)
                    if (Breakable(props[i].kind) && PropSolid(i) >= 0) _breakProps.Add(i);
                return _breakProps;
            }
        }

        /// <summary>
        /// The parked cars and trucks with a solid, as indices into <see cref="props"/>, in layout order (session 19:
        /// they break). The rules and every client count them the same way, so a Car event names one by its place here.
        /// </summary>
        public List<int> CarProps
        {
            get
            {
                if (_carProps != null) return _carProps;
                _carProps = new List<int>();
                for (int i = 0; i < props.Count; i++)
                    if (props[i].kind == PropKind.Car && PropSolid(i) >= 0) _carProps.Add(i);
                return _carProps;
            }
        }

        /// <summary>Gaps the narrow-gap pass closed (x) and opened (y), and the ones it had to leave (z).</summary>
        public Vector3Int NarrowGaps { get; private set; }

        /// <summary>
        /// Session 18 (owner: "colliders wrongfully blocking path, while visible there was a path"): two solids with a
        /// strip of open ground between them narrower than a fighter (0.12 to 1.1 m; a fighter needs twice
        /// fighterRadius) read as a way through on screen but stop everyone. Before the grid is built, the smaller prop
        /// of each such pair slides along the gap until it touches the other; if that would push it into something
        /// else, it slides away until the gap is 1.25 m. Buildings, landmarks and solids that are not props never move.
        /// </summary>
        private Vector3Int CloseNarrowGaps()
        {
            const float Low = 0.12f, High = 1.1f, Open = 1.25f, Body = 1.6f;
            float step = CannonSettings.Current.stepHeight;
            Dictionary<int, int> propOf = new Dictionary<int, int>();
            for (int k = 0; k < props.Count; k++)
                if (_propSolid[k] >= 0 && props[k].kind != PropKind.Landmark && props[k].kind != PropKind.Statue && props[k].kind != PropKind.Fountain)
                    propOf[_propSolid[k]] = k;
            bool Blocks(Solid s) => (s.flags & SolidFlags.Move) != 0 && s.min.y < Body && s.max.y > step;
            bool Hits(Solid s, int self, int other)
            {
                for (int i = 0; i < collision.Count; i++)
                {
                    if (i == self || i == other) continue;
                    Solid o = collision[i];
                    if (!Blocks(o)) continue;
                    if (s.min.x < o.max.x - 0.01f && s.max.x > o.min.x + 0.01f && s.min.z < o.max.z - 0.01f && s.max.z > o.min.z + 0.01f) return true;
                }
                return false;
            }
            int closed = 0, opened = 0, left = 0;
            for (int pass = 0; pass < 3; pass++)
            {
                bool changed = false;
                for (int i = 0; i < collision.Count; i++)
                for (int j = i + 1; j < collision.Count; j++)
                {
                    Solid a = collision[i], b = collision[j];
                    if (!Blocks(a) || !Blocks(b)) continue;
                    for (int ax = 0; ax < 2; ax++)
                    {
                        float aMin = ax == 0 ? a.min.x : a.min.z, aMax = ax == 0 ? a.max.x : a.max.z;
                        float bMin = ax == 0 ? b.min.x : b.min.z, bMax = ax == 0 ? b.max.x : b.max.z;
                        float gap = Mathf.Max(bMin - aMax, aMin - bMax);
                        float over = ax == 0 ? Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z) : Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
                        if (gap < Low || gap > High || over < 0.3f) continue;
                        // Filled by a third solid: no visible way through
                        float mu = aMax < bMin ? (aMax + bMin) * 0.5f : (bMax + aMin) * 0.5f;
                        float mv = ax == 0 ? (Mathf.Max(a.min.z, b.min.z) + Mathf.Min(a.max.z, b.max.z)) * 0.5f : (Mathf.Max(a.min.x, b.min.x) + Mathf.Min(a.max.x, b.max.x)) * 0.5f;
                        Vector2 mid = ax == 0 ? new Vector2(mu, mv) : new Vector2(mv, mu);
                        bool filled = false;
                        for (int k = 0; k < collision.Count && !filled; k++)
                        {
                            Solid o = collision[k];
                            filled = k != i && k != j && Blocks(o) && mid.x > o.min.x && mid.x < o.max.x && mid.y > o.min.z && mid.y < o.max.z;
                        }
                        if (filled) continue;
                        // The smaller prop moves
                        bool aProp = propOf.ContainsKey(i), bProp = propOf.ContainsKey(j);
                        if (!aProp && !bProp) { left++; continue; }
                        float areaA = (a.max.x - a.min.x) * (a.max.z - a.min.z), areaB = (b.max.x - b.min.x) * (b.max.z - b.min.z);
                        bool moveA = aProp && (!bProp || areaA <= areaB);
                        int mover = moveA ? i : j, still = moveA ? j : i;
                        Solid m = moveA ? a : b;
                        // Towards the other: +1 when the mover lies on the low side
                        float towards = (moveA ? aMax < bMin : bMax < aMin) ? 1f : -1f;
                        Vector3 axis = ax == 0 ? Vector3.right : Vector3.forward;
                        Vector3 shut = axis * (towards * (gap - 0.02f)), wide = axis * (-towards * (Open - gap));
                        Vector3 d;
                        if (!Hits(new Solid(m.min + shut, m.max + shut, m.flags), mover, still)) { d = shut; closed++; }
                        else if (!Hits(new Solid(m.min + wide, m.max + wide, m.flags), mover, still)) { d = wide; opened++; }
                        else { left++; continue; }
                        collision.Replace(mover, new Solid(m.min + d, m.max + d, m.flags));
                        int pi = propOf[mover];
                        Prop p = props[pi];
                        // Whatever is stacked on it (a second container, a crate) goes along
                        for (int k = 0; k < props.Count; k++)
                        {
                            Prop q = props[k];
                            if (k == pi || q.min.y < p.max.y - 0.01f || Mathf.Abs(q.min.x - p.min.x) > 0.01f || Mathf.Abs(q.max.x - p.max.x) > 0.01f ||
                                Mathf.Abs(q.min.z - p.min.z) > 0.01f || Mathf.Abs(q.max.z - p.max.z) > 0.01f) continue;
                            q.min += d;
                            q.max += d;
                            props[k] = q;
                            if (_propSolid[k] >= 0)
                            {
                                Solid qs = collision[_propSolid[k]];
                                collision.Replace(_propSolid[k], new Solid(qs.min + d, qs.max + d, qs.flags));
                            }
                        }
                        p.min += d;
                        p.max += d;
                        props[pi] = p;
                        changed = true;
                        break;
                    }
                }
                if (!changed) break;
            }
            return new Vector3Int(closed, opened, left);
        }

        /// <summary>A prop standing on <paramref name="y"/>, centred at (x, z).</summary>
        private void AddPropAt(PropKind kind, float x, float z, Vector3 size, SolidFlags flags, float y = 0f, byte colour = 0)
        {
            Vector3 half = new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
            Vector3 b = new Vector3(x, y, z);
            AddProp(kind, b - half, b + half + new Vector3(0f, size.y, 0f), flags, colour);
        }

        private void AddSpot(float x, float z, int tier, float y = 0f) =>
            lootSpots.Add(new LootSpot { position = new Vector3(x, y, z), tier = (byte)tier });

        /// <summary>Buildings round the block's edge with 4 m alleys into a courtyard (cover, loot, a dumpster).</summary>
        private void RegularBlock(Vector2 min, Vector2 max, int ring)
        {
            float bx0 = min.x + Sidewalk, bx1 = max.x - Sidewalk, bz0 = min.y + Sidewalk, bz1 = max.y - Sidewalk;
            float hMin = ring >= 2 ? 16f : 9f, hMax = ring >= 2 ? 34f : 20f;
            float d = _rng.Range(14f, 19f);
            const float alley = 4f;

            // South and north rows span the block; west and east rows fit between them with an alley at each end
            BuildRow(bx0, bx1, bz0, bz0 + d, true, _rng.Range(2, 4), hMin, hMax);
            BuildRow(bx0, bx1, bz1 - d, bz1, true, _rng.Range(2, 4), hMin, hMax);
            BuildRow(bz0 + d + alley, bz1 - d - alley, bx0, bx0 + d, false, _rng.Range(1, 3), hMin, hMax);
            BuildRow(bz0 + d + alley, bz1 - d - alley, bx1 - d, bx1, false, _rng.Range(1, 3), hMin, hMax);

            // Courtyard
            float cx0 = bx0 + d, cx1 = bx1 - d, cz0 = bz0 + d, cz1 = bz1 - d;
            Vector2 c = new Vector2((cx0 + cx1) * 0.5f, (cz0 + cz1) * 0.5f);
            int covers = _rng.Range(2, 5);
            for (int k = 0; k < covers; k++)
            {
                float x = _rng.Range(cx0 + 3f, cx1 - 3f), z = _rng.Range(cz0 + 3f, cz1 - 3f);
                if (_rng.Chance(0.5f)) AddPropAt(PropKind.Crate, x, z, new Vector3(1.1f, 1.1f, 1.1f), SolidFlags.Solid, 0f, (byte)_rng.Range(0, 4));
                else AddPropAt(PropKind.Dumpster, x, z, _rng.Chance(0.5f) ? new Vector3(2f, 1.4f, 1.1f) : new Vector3(1.1f, 1.4f, 2f), SolidFlags.Solid, 0f, (byte)_rng.Range(0, 3));
            }
            AddSpot(c.x + _rng.Range(-4f, 4f), c.y + _rng.Range(-4f, 4f), 0);
            AddSpot(c.x + _rng.Range(-8f, 8f), c.y + _rng.Range(-8f, 8f), 0);

            // One loot spot on each sidewalk
            AddSpot(_rng.Range(bx0 + 6f, bx1 - 6f), min.y + 1.5f, 0);
            AddSpot(_rng.Range(bx0 + 6f, bx1 - 6f), max.y - 1.5f, 0);
            AddSpot(min.x + 1.5f, _rng.Range(bz0 + 6f, bz1 - 6f), 0);
            AddSpot(max.x - 1.5f, _rng.Range(bz0 + 6f, bz1 - 6f), 0);
        }

        /// <summary>
        /// A row of <paramref name="count"/> buildings with 4 m alleys between them. Along x: [a0, a1] is the x span
        /// and [b0, b1] the z depth; along z it is the other way round. Sometimes a lot is left empty.
        /// </summary>
        private void BuildRow(float a0, float a1, float b0, float b1, bool alongX, int count, float hMin, float hMax)
        {
            const float alley = 4f;
            float length = a1 - a0;
            if (length < 6f) return;
            float each = (length - alley * (count - 1)) / count;
            for (int k = 0; k < count; k++)
            {
                float s0 = a0 + k * (each + alley), s1 = s0 + each;
                if (count > 1 && _rng.Chance(0.08f)) continue;
                float h = Mathf.Round(_rng.Range(hMin, hMax));
                BuildingStyle style = h > 22f ? BuildingStyle.Tower : (h < 12f ? BuildingStyle.House : BuildingStyle.Shop);
                if (alongX) AddBuilding(s0, b0, s1, b1, h, style);
                else AddBuilding(b0, s0, b1, s1, h, style);
            }
        }

        private void Plaza(Vector2 min, Vector2 max)
        {
            AddPlace("CITY HALL PLAZA", PlaceKind.Plaza, min, max, 2);
            Vector2 c = (min + max) * 0.5f;
            AddBuilding(c.x - 20f, max.y - 19f, c.x + 20f, max.y - 3f, 14f, BuildingStyle.CityHall);
            // Session 15: a clock tower on City Hall, the map's middle seen from anywhere (a landmark)
            if (shooter) AddPropAt(PropKind.Landmark, c.x, max.y - 11f, new Vector3(6f, 12f, 6f), SolidFlags.Solid, 14f, (byte)LandmarkKind.ClockTower);
            AddPropAt(PropKind.Steps, c.x, max.y - 21f, new Vector3(24f, 0.4f, 4f), SolidFlags.Walkable | SolidFlags.Shots);
            AddPropAt(PropKind.Fountain, c.x, c.y - 2f, new Vector3(7f, 1f, 7f), SolidFlags.Solid);
            foreach (float sx in new[] { -16f, 16f })
            foreach (float sz in new[] { -16f, 10f })
                AddPropAt(PropKind.Statue, c.x + sx, c.y + sz, new Vector3(1.6f, 3.6f, 1.6f), SolidFlags.Move | SolidFlags.Shots | SolidFlags.Sight);
            foreach (float sx in new[] { -26f, -8f, 8f, 26f })
            {
                AddPropAt(PropKind.Planter, c.x + sx, c.y - 22f, new Vector3(6f, 0.9f, 1.4f), SolidFlags.Solid);
                AddPropAt(PropKind.Planter, c.x + sx * 0.6f, c.y + 2f + (sx > 0 ? 6f : -6f), new Vector3(1.4f, 0.9f, 5f), SolidFlags.Solid);
            }
            for (int k = 0; k < 12; k++)
            {
                float a = k / 12f * Mathf.PI * 2f;
                AddSpot(c.x + Mathf.Cos(a) * (k % 2 == 0 ? 11f : 24f), c.y - 4f + Mathf.Sin(a) * (k % 2 == 0 ? 9f : 22f), 2);
            }
        }

        private void Docks(Vector2 min, Vector2 max)
        {
            AddPlace("CONTAINER DOCKS", PlaceKind.Docks, min, max, 1);
            // A maze of containers in a loose grid; some lie the other way, some are stacked two high
            for (float z = min.y + 6f; z < max.y - 5f; z += 8f)
            for (float x = min.x + 8f; x < max.x - 6f; x += 14f)
            {
                if (_rng.Chance(0.22f)) continue;
                bool alongX = _rng.Chance(0.7f);
                Vector3 size = alongX ? new Vector3(12f, 2.6f, 2.5f) : new Vector3(2.5f, 2.6f, 12f);
                float px = x + _rng.Range(-1.5f, 1.5f), pz = z + _rng.Range(-1f, 1f);
                byte colour = (byte)_rng.Range(0, 6);
                AddPropAt(PropKind.Container, px, pz, size, SolidFlags.Solid, 0f, colour);
                if (_rng.Chance(0.25f)) AddPropAt(PropKind.Container, px, pz, size, SolidFlags.Solid, 2.6f, (byte)_rng.Range(0, 6));
                else if (_rng.Chance(0.3f)) AddSpot(px + (alongX ? 0f : 2.6f), pz + (alongX ? 2.4f : 0f), 1);
            }
            for (int k = 0; k < 6; k++) AddSpot(_rng.Range(min.x + 4f, max.x - 4f), min.y + 2f, 1);
        }

        private void CarLot(Vector2 min, Vector2 max)
        {
            AddPlace("CAR LOT", PlaceKind.CarLot, min, max, 1);
            AddBuilding(max.x - 17f, max.y - 15f, max.x - 3f, max.y - 3f, 6f, BuildingStyle.Shop);
            // Session 15: the lot's sign on a tall pole at its street corner (a landmark)
            if (shooter) AddPropAt(PropKind.Landmark, max.x - 5f, min.y + 5f, new Vector3(3.2f, 11f, 0.8f), SolidFlags.Solid, 0f, (byte)LandmarkKind.Pylon);
            for (int row = 0; row < 4; row++)
            {
                float z = min.y + 10f + row * 13f;
                for (int k = 0; k < 7; k++)
                {
                    if (_rng.Chance(0.25f)) continue;
                    float x = min.x + 8f + k * 6.5f;
                    if (x > max.x - 22f && z > max.y - 20f) continue;
                    AddPropAt(PropKind.Car, x, z, new Vector3(2.1f, 1.5f, 4.4f), SolidFlags.Solid, 0f, (byte)_rng.Range(0, 8));
                }
                AddSpot(min.x + 6f + _rng.Range(0f, 40f), z + 6.5f, 1);
                AddSpot(min.x + 6f + _rng.Range(0f, 40f), z + 6.5f, 1);
            }
            AddSpot(max.x - 10f, max.y - 19f, 1);
        }

        private void GasStation(Vector2 min, Vector2 max)
        {
            AddPlace("GAS STATION", PlaceKind.GasStation, min, max, 1);
            Vector2 c = (min + max) * 0.5f;
            AddBuilding(max.x - 19f, c.y - 9f, max.x - 4f, c.y + 9f, 5.5f, BuildingStyle.Shop);
            AddPropAt(PropKind.Canopy, c.x - 8f, c.y, new Vector3(30f, 0.6f, 20f), SolidFlags.Walkable | SolidFlags.Shots | SolidFlags.Sight, 5f);
            foreach (float px in new[] { -18f, -8f, 2f })
            foreach (float pz in new[] { -5f, 5f })
                AddPropAt(PropKind.Pump, c.x + px, c.y + pz, new Vector3(0.9f, 1.6f, 0.7f), SolidFlags.Move | SolidFlags.Shots);
            foreach (float pz in new[] { -5f, 5f })
                AddPropAt(PropKind.Post, c.x - 8f, c.y + pz * 1.6f, new Vector3(0.5f, 5f, 0.5f), SolidFlags.Move | SolidFlags.Shots);
            AddPropAt(PropKind.Car, c.x - 13f, c.y - 2.5f, new Vector3(4.4f, 1.5f, 2.1f), SolidFlags.Solid, 0f, (byte)_rng.Range(0, 8));
            AddPropAt(PropKind.Car, min.x + 8f, max.y - 8f, new Vector3(2.1f, 1.5f, 4.4f), SolidFlags.Solid, 0f, (byte)_rng.Range(0, 8));
            // Session 15: the price sign on its pole by the street (a landmark)
            if (shooter) AddPropAt(PropKind.Landmark, min.x + 5f, min.y + 6f, new Vector3(0.8f, 12f, 3.2f), SolidFlags.Solid, 0f, (byte)LandmarkKind.Pylon);
            for (int k = 0; k < 9; k++) AddSpot(_rng.Range(min.x + 5f, max.x - 22f), _rng.Range(min.y + 5f, max.y - 5f), 1);
            AddSpot(max.x - 11f, c.y - 12f, 1);
        }

        private void Construction(Vector2 min, Vector2 max)
        {
            AddPlace("CONSTRUCTION SITE", PlaceKind.Construction, min, max, 1);
            // A concrete core nobody can climb, and a two-level scaffold reached by crate stairs (1.1 m a step)
            AddBuilding(max.x - 18f, max.y - 18f, max.x - 6f, max.y - 6f, 24f, BuildingStyle.Unfinished);
            // Session 15: a tower crane over the site (GDD: a crane), its mast the solid part (a landmark)
            if (shooter) AddPropAt(PropKind.Landmark, max.x - 10f, min.y + 10f, new Vector3(2.4f, 32f, 2.4f), SolidFlags.Solid, 0f, (byte)LandmarkKind.Crane);
            float px = min.x + 12f, pz = min.y + 30f;
            AddPropAt(PropKind.Platform, px + 10f, pz, new Vector3(20f, 0.4f, 7f), SolidFlags.Walkable | SolidFlags.Shots | SolidFlags.Move, 2.9f);
            AddPropAt(PropKind.Platform, px + 14f, pz + 2f, new Vector3(12f, 0.4f, 4f), SolidFlags.Walkable | SolidFlags.Shots | SolidFlags.Move, 6.2f);
            foreach (float sx in new[] { 0.5f, 19.5f })
            foreach (float sz in new[] { -3.2f, 3.2f })
                AddPropAt(PropKind.Post, px + sx, pz + sz, new Vector3(0.3f, 2.9f, 0.3f), SolidFlags.Move | SolidFlags.Shots);
            AddPropAt(PropKind.Crate, px - 1.6f, pz, new Vector3(1.2f, 1.1f, 1.2f), SolidFlags.Solid, 0f, 1);
            AddPropAt(PropKind.Crate, px - 1.6f, pz + 1.4f, new Vector3(1.2f, 2.2f, 1.2f), SolidFlags.Solid, 0f, 2);
            // Second level: stairs on the first platform (its top is at 3.3)
            AddPropAt(PropKind.Crate, px + 4f, pz + 1.2f, new Vector3(1.2f, 1.1f, 1.2f), SolidFlags.Solid, 3.3f, 1);
            AddPropAt(PropKind.Crate, px + 5.4f, pz + 1.2f, new Vector3(1.2f, 2.2f, 1.2f), SolidFlags.Solid, 3.3f, 2);
            for (int k = 0; k < 5; k++)
                AddPropAt(_rng.Chance(0.5f) ? PropKind.Pipes : PropKind.Mixer, _rng.Range(min.x + 6f, max.x - 24f), _rng.Range(min.y + 6f, min.y + 22f),
                    _rng.Chance(0.5f) ? new Vector3(6f, 1.2f, 2.4f) : new Vector3(2f, 2f, 2f), SolidFlags.Solid);
            AddSpot(px + 6f, pz, 1, 3.3f);
            AddSpot(px + 16f, pz - 1.5f, 1, 3.3f);
            AddSpot(px + 15f, pz + 2f, 1, 6.6f);
            for (int k = 0; k < 7; k++) AddSpot(_rng.Range(min.x + 5f, max.x - 22f), _rng.Range(min.y + 5f, max.y - 5f), 1);
        }

        private void Park(Vector2 min, Vector2 max)
        {
            AddPlace("CENTRAL PARK", PlaceKind.Park, min, max, 1);
            Vector2 c = (min + max) * 0.5f;
            AddPropAt(PropKind.Pond, c.x + 12f, c.y - 14f, new Vector3(16f, 0.4f, 10f), SolidFlags.Move);
            // Bandstand: a floor to stand on and a roof on four posts
            AddPropAt(PropKind.Bandstand, c.x - 10f, c.y + 10f, new Vector3(9f, 0.5f, 9f), SolidFlags.Walkable | SolidFlags.Shots);
            AddPropAt(PropKind.Canopy, c.x - 10f, c.y + 10f, new Vector3(10f, 0.4f, 10f), SolidFlags.Walkable | SolidFlags.Shots | SolidFlags.Sight, 3.8f);
            foreach (float sx in new[] { -4f, 4f })
            foreach (float sz in new[] { -4f, 4f })
                AddPropAt(PropKind.Post, c.x - 10f + sx, c.y + 10f + sz, new Vector3(0.35f, 3.3f, 0.35f), SolidFlags.Move | SolidFlags.Shots, 0.5f);
            // Session 15: an obelisk in the park's south-west lawn (a landmark)
            if (shooter) AddPropAt(PropKind.Landmark, c.x - 16f, c.y - 16f, new Vector3(2.2f, 14f, 2.2f), SolidFlags.Solid, 0f, (byte)LandmarkKind.Obelisk);
            // Hedges hide you but stop no bullets (GDD)
            for (int k = 0; k < 9; k++)
            {
                bool alongX = _rng.Chance(0.5f);
                float x = _rng.Range(min.x + 6f, max.x - 6f), z = _rng.Range(min.y + 6f, max.y - 6f);
                if (shooter && Mathf.Abs(x - (c.x - 16f)) < (alongX ? 6f : 2.5f) && Mathf.Abs(z - (c.y - 16f)) < (alongX ? 2.5f : 6f)) continue;
                AddPropAt(PropKind.Hedge, x, z, alongX ? new Vector3(8f, 1.5f, 1.2f) : new Vector3(1.2f, 1.5f, 8f), SolidFlags.Move | SolidFlags.Sight);
            }
            for (int k = 0; k < 22; k++)
            {
                float x = _rng.Range(min.x + 3f, max.x - 3f), z = _rng.Range(min.y + 3f, max.y - 3f);
                if (Mathf.Abs(x - (c.x + 12f)) < 10f && Mathf.Abs(z - (c.y - 14f)) < 7f) continue;
                if (Mathf.Abs(x - (c.x - 10f)) < 7f && Mathf.Abs(z - (c.y + 10f)) < 7f) continue;
                if (shooter && Mathf.Abs(x - (c.x - 16f)) < 3f && Mathf.Abs(z - (c.y - 16f)) < 3f) continue;
                AddPropAt(PropKind.Tree, x, z, new Vector3(0.7f, 4.5f, 0.7f), SolidFlags.Move | SolidFlags.Shots);
            }
            for (int k = 0; k < 9; k++) AddSpot(_rng.Range(min.x + 5f, max.x - 5f), _rng.Range(min.y + 5f, max.y - 5f), 1);
            AddSpot(c.x - 10f, c.y + 10f, 1, 0.5f);
        }

        private void Market(Vector2 min, Vector2 max)
        {
            AddPlace("MARKET STREET", PlaceKind.Market, min, max, 1);
            float bx0 = min.x + Sidewalk, bx1 = max.x - Sidewalk;
            BuildRow(bx0, bx1, min.y + Sidewalk, min.y + Sidewalk + 18f, true, 3, 9f, 15f);
            BuildRow(bx0, bx1, max.y - Sidewalk - 18f, max.y - Sidewalk, true, 3, 9f, 15f);
            float c = (min.y + max.y) * 0.5f;
            // Two rows of stalls down a pedestrian lane: short sight lines, shotgun country
            for (float x = bx0 + 4f; x < bx1 - 3f; x += 6f)
            {
                if (_rng.Chance(0.8f)) AddPropAt(PropKind.Stall, x, c - 7f, new Vector3(3.2f, 2.3f, 2.2f), SolidFlags.Solid, 0f, (byte)_rng.Range(0, 6));
                if (_rng.Chance(0.8f)) AddPropAt(PropKind.Stall, x + 3f, c + 7f, new Vector3(3.2f, 2.3f, 2.2f), SolidFlags.Solid, 0f, (byte)_rng.Range(0, 6));
                if (_rng.Chance(0.25f)) AddPropAt(PropKind.Crate, x + 1.5f, c + _rng.Range(-2f, 2f), new Vector3(1.1f, 1.1f, 1.1f), SolidFlags.Solid, 0f, 0);
            }
            // Session 15: a gate arch over each end of the lane (a landmark); only its two posts are solid
            if (shooter)
                foreach (float x in new[] { min.x + 1.6f, max.x - 1.6f })
                {
                    AddProp(PropKind.Landmark, new Vector3(x - 0.5f, 0f, c - 11.5f), new Vector3(x + 0.5f, 7f, c + 11.5f), SolidFlags.None, (byte)LandmarkKind.Arch);
                    foreach (float z in new[] { c - 11f, c + 11f })
                        collision.Add(Solid.FromCenter(new Vector3(x, 0f, z), new Vector3(1f, 6.2f, 1f), SolidFlags.Solid));
                }
            for (int k = 0; k < 12; k++) AddSpot(_rng.Range(bx0 + 3f, bx1 - 3f), c + _rng.Range(-4.5f, 4.5f), 1);
        }

        private void RooftopRow(Vector2 min, Vector2 max)
        {
            AddPlace("ROOFTOP ROW", PlaceKind.RooftopRow, min, max, 1);
            // Low buildings in a 3 x 2 grid joined by planks; crate stairs up the first one
            const float gap = 4f, roof = 5.5f;
            float w = (BlockSize - 2f * Sidewalk - 2f * gap) / 3f, d = 18f;
            float z0 = min.y + 10f, z1 = max.y - 10f - d;
            for (int r = 0; r < 2; r++)
            for (int k = 0; k < 3; k++)
            {
                float x0 = min.x + Sidewalk + k * (w + gap);
                float bz = r == 0 ? z0 : z1;
                float h = (k + r) % 2 == 0 ? roof : roof + 1.1f;
                AddBuilding(x0, bz, x0 + w, bz + d, h, BuildingStyle.House);
                AddSpot(x0 + w * 0.5f, bz + d * 0.5f, 1, h);
                if (k < 2) AddPropAt(PropKind.Plank, x0 + w + gap * 0.5f, bz + d * 0.5f, new Vector3(gap + 1f, 0.25f, 1.4f), SolidFlags.Walkable, Mathf.Min(h, (k + 1 + r) % 2 == 0 ? roof : roof + 1.1f) - 0.25f);
            }
            float sx = min.x + Sidewalk + 2f, sz = z0 - 1.2f;
            for (int k = 0; k < 5; k++)
                AddPropAt(PropKind.Crate, sx + k * 1.3f, sz, new Vector3(1.25f, 1.1f * (k + 1), 1.25f), SolidFlags.Solid, 0f, (byte)(k % 4));
            // Session 15: a billboard on the middle north roof, over both streets (a landmark)
            if (shooter) AddPropAt(PropKind.Landmark, min.x + Sidewalk + w * 1.5f + gap, z1 + d - 2.5f, new Vector3(9f, 4.5f, 0.6f), SolidFlags.Solid, roof, (byte)LandmarkKind.Billboard);
            for (int k = 0; k < 6; k++) AddSpot(_rng.Range(min.x + 5f, max.x - 5f), (min.y + max.y) * 0.5f + _rng.Range(-4f, 4f), 1);
        }

        // ------------------------------------------------------------------ streets

        /// <summary>Wrecked cars by the kerb, barriers and the odd loot spot along every street segment.</summary>
        private void BuildStreets()
        {
            for (int s = 0; s <= Blocks; s++)
            for (int b = 0; b < Blocks; b++)
            {
                float street = StreetCenter(s);
                float a0 = BlockMin(b), a1 = a0 + BlockSize;
                StreetSegment(street, a0, a1, true);
                StreetSegment(street, a0, a1, false);
            }
        }

        private void StreetSegment(float street, float a0, float a1, bool alongZ)
        {
            int cars = _rng.Range(0, 3);
            for (int k = 0; k < cars; k++)
            {
                float a = _rng.Range(a0 + 6f, a1 - 6f);
                float side = _rng.Chance(0.5f) ? -6.5f : 6.5f;
                if (Mathf.Abs(street + side) > Half - 4f) side = -side;
                Vector3 size = alongZ ? new Vector3(2.1f, 1.5f, 4.4f) : new Vector3(4.4f, 1.5f, 2.1f);
                if (alongZ) AddPropAt(PropKind.Car, street + side, a, size, SolidFlags.Solid, 0f, (byte)_rng.Range(0, 8));
                else AddPropAt(PropKind.Car, a, street + side, size, SolidFlags.Solid, 0f, (byte)_rng.Range(0, 8));
            }
            if (_rng.Chance(0.3f))
            {
                float a = _rng.Range(a0 + 8f, a1 - 8f);
                float off = _rng.Range(-3f, 3f);
                Vector3 size = alongZ ? new Vector3(3f, 1.0f, 0.6f) : new Vector3(0.6f, 1.0f, 3f);
                if (alongZ) AddPropAt(PropKind.Barrier, street + off, a, size, SolidFlags.Solid);
                else AddPropAt(PropKind.Barrier, a, street + off, size, SolidFlags.Solid);
            }
            if (_rng.Chance(0.45f))
            {
                float a = _rng.Range(a0 + 4f, a1 - 4f), off = _rng.Range(-5f, 5f);
                if (alongZ) AddSpot(street + off, a, 0);
                else AddSpot(a, street + off, 0);
            }
        }
    }
}
