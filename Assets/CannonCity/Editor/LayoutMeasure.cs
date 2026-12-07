using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// Shooter level-design numbers for a Map 1 layout (session 15), to judge a layout pass before and after: lanes
    /// through each block, how far open ground is from cover and how far apart cover comes along the streets, how long
    /// the sightlines are, what can be climbed and which roofs props lead up to, and the landmarks. Reads only the
    /// layout (its props, buildings and collision), so it needs no scene.
    /// </summary>
    public static class LayoutMeasure
    {
        public sealed class Numbers
        {
            public string label;
            public int buildings, props, solids, lootSpots, ladders, tall, spotsBlocked;
            public readonly int[] lanesNS = new int[MapLayout.Blocks * MapLayout.Blocks], lanesEW = new int[MapLayout.Blocks * MapLayout.Blocks];
            public readonly string[] blockName = new string[MapLayout.Blocks * MapLayout.Blocks];
            public int samples, streetSamples, coverPieces;
            public float coverWithin5, coverWithin7, streetWithin5, blockWithin5, coverMean, coverP90;
            public float gapMean, gapP90, gapMax;
            public float sightMean, sightMedian, sightP90, sightMax, sightOver60;
            public float streetSightMean, streetSightP90, streetSightMax, streetSightOver60;
            public int climbables, roofsByProps;
            public float climbWithin15;
            public int landmarks, monuments;
            public float landmarkWithin30;
            public readonly List<string> landmarkList = new List<string>();
        }

        private const float Eye = 1.5f;

        public static Numbers Measure(MapLayout map, string label)
        {
            CannonSettings cfg = CannonSettings.Current;
            Numbers n = new Numbers
            {
                label = label,
                buildings = map.buildings.Count,
                props = map.props.Count,
                solids = map.collision.Count,
                lootSpots = map.lootSpots.Count,
                ladders = map.Ladders.Count,
                tall = map.buildings.Count(b => b.max.y - b.min.y >= cfg.cutawayMinHeight)
            };
            Lanes(map, n);
            Open(map, cfg, out List<Vector3> open);
            Cover(map, n, open);
            Sight(map, n, open);
            Climb(map, cfg, n, open);
            Landmarks(map, n, open);
            foreach (LootSpot s in map.lootSpots)
                if (s.position.y < 0.1f && (map.collision.Blocked(s.position, 0.45f, 1.7f, cfg.stepHeight) || map.collision.GroundHeight(s.position.x, s.position.z, 0.45f, 3f) > 0.3f))
                    n.spotsBlocked++;
            return n;
        }

        // ------------------------------------------------------------------ lanes

        /// <summary>
        /// Lanes through each block, north-south and east-west: the separate openings on the entry side's building line
        /// that lead through to the far side without the sidewalks along the other two sides, counted at both ends (the
        /// fewer). Walls here are what a fighter cannot see over: buildings and props 2 m tall or more, a metre wide or
        /// long or more (containers, stalls, kiosks, garden walls); cover lower than that is not a wall.
        /// </summary>
        private static void Lanes(MapLayout map, Numbers n)
        {
            const int cells = 70;
            for (int j = 0; j < MapLayout.Blocks; j++)
            for (int i = 0; i < MapLayout.Blocks; i++)
            {
                float x0 = MapLayout.BlockMin(i), z0 = MapLayout.BlockMin(j);
                bool[,] open = new bool[cells, cells];
                for (int a = 0; a < cells; a++)
                for (int b = 0; b < cells; b++)
                    open[a, b] = !WallAt(map, x0 + a + 0.5f, z0 + b + 0.5f);
                int k = j * MapLayout.Blocks + i;
                n.lanesNS[k] = Through(open, cells, true);
                n.lanesEW[k] = Through(open, cells, false);
                MapPlace p = map.PlaceAt(x0 + 35f, z0 + 35f);
                n.blockName[k] = p != null ? p.name : "block";
            }
        }

        private static readonly List<int> Scratch = new List<int>(64);

        private static bool WallAt(MapLayout map, float x, float z)
        {
            const float r = 0.5f;
            MapCollision c = map.collision;
            c.Query(x - r, z - r, x + r, z + r, Scratch);
            foreach (int i in Scratch)
            {
                Solid s = c[i];
                if ((s.flags & SolidFlags.Move) == 0 || s.min.y > 0.5f || s.max.y - s.min.y < 2f) continue;
                // Not poles, trees or posts: a metre long at least
                if (Mathf.Max(s.max.x - s.min.x, s.max.z - s.min.z) < 1f) continue;
                float dx = x - Mathf.Clamp(x, s.min.x, s.max.x), dz = z - Mathf.Clamp(z, s.min.z, s.max.z);
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        private static int Through(bool[,] open, int cells, bool northSouth)
        {
            int side = (int)MapLayout.Sidewalk;
            bool IsOpen(int u, int v) => northSouth ? open[u, v] : open[v, u];
            bool[,] fromStart = Flood(IsOpen, cells, side, true), fromEnd = Flood(IsOpen, cells, side, false);
            int Runs(int v)
            {
                int runs = 0;
                bool inRun = false;
                for (int u = side; u < cells - side; u++)
                {
                    bool t = fromStart[u, v] && fromEnd[u, v];
                    if (t && !inRun) runs++;
                    inRun = t;
                }
                return runs;
            }
            return Math.Min(Runs(side + 1), Runs(cells - side - 2));
        }

        /// <summary>Cells reached from the start (or end) sidewalk, staying off the two sidewalks along the way.</summary>
        private static bool[,] Flood(Func<int, int, bool> open, int cells, int side, bool fromStart)
        {
            bool[,] seen = new bool[cells, cells];
            Queue<(int, int)> q = new Queue<(int, int)>();
            for (int u = side; u < cells - side; u++)
            for (int v = 0; v < side; v++)
            {
                int vv = fromStart ? v : cells - 1 - v;
                if (!open(u, vv)) continue;
                seen[u, vv] = true;
                q.Enqueue((u, vv));
            }
            while (q.Count > 0)
            {
                (int u, int v) = q.Dequeue();
                foreach ((int du, int dv) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int a = u + du, b = v + dv;
                    if (a < side || a >= cells - side || b < 0 || b >= cells || seen[a, b] || !open(a, b)) continue;
                    seen[a, b] = true;
                    q.Enqueue((a, b));
                }
            }
            return seen;
        }

        // ------------------------------------------------------------------ open ground and cover

        /// <summary>Street-level ground a fighter can stand on, every 2 m over the city's land.</summary>
        private static void Open(MapLayout map, CannonSettings cfg, out List<Vector3> open)
        {
            open = new List<Vector3>(60000);
            float h = MapLayout.Half - 1f;
            for (float x = -h; x <= h; x += 2f)
            for (float z = -h; z <= h; z += 2f)
            {
                Vector3 p = new Vector3(x, 0f, z);
                if (map.collision.Blocked(p, cfg.fighterRadius, 1.7f, cfg.stepHeight)) continue;
                if (map.collision.GroundHeight(x, z, 0.3f, 3f) > 0.3f) continue;
                open.Add(p);
            }
        }

        private static readonly HashSet<PropKind> CoverKinds = new HashSet<PropKind>
        {
            PropKind.Car, PropKind.Dumpster, PropKind.Barrier, PropKind.Sandbags, PropKind.Crate, PropKind.Container, PropKind.Planter, PropKind.Fountain,
            PropKind.Statue, PropKind.Hedge, PropKind.Stall, PropKind.Pump, PropKind.Pipes, PropKind.Mixer, PropKind.Shelter, PropKind.Kiosk, PropKind.Wall
        };

        /// <summary>Hard or soft cover a fighter can duck behind: on the ground, 0.8 to 4.5 m tall, not a pole.</summary>
        public static bool IsCover(Prop p) =>
            CoverKinds.Contains(p.kind) && p.min.y < 0.3f && p.max.y - p.min.y >= 0.8f && p.max.y - p.min.y <= 4.5f &&
            Mathf.Min(p.max.x - p.min.x, p.max.z - p.min.z) >= 0.5f && Mathf.Abs(p.min.z) < MapLayout.Half;

        /// <summary>A coarse grid of rectangles for nearest-distance questions.</summary>
        private sealed class Rects
        {
            private const float Cell = 10f;
            private readonly Dictionary<long, List<(Vector2 min, Vector2 max)>> _grid = new Dictionary<long, List<(Vector2, Vector2)>>();
            public int Count;

            private static long Key(int a, int b) => ((long)a << 32) ^ (uint)b;

            public void Add(Vector2 min, Vector2 max)
            {
                Count++;
                for (int a = Mathf.FloorToInt(min.x / Cell); a <= Mathf.FloorToInt(max.x / Cell); a++)
                for (int b = Mathf.FloorToInt(min.y / Cell); b <= Mathf.FloorToInt(max.y / Cell); b++)
                {
                    if (!_grid.TryGetValue(Key(a, b), out var list)) _grid[Key(a, b)] = list = new List<(Vector2, Vector2)>();
                    list.Add((min, max));
                }
            }

            /// <summary>Distance (flat) from a point to the nearest rectangle, up to <paramref name="limit"/>.</summary>
            public float Nearest(float x, float z, float limit)
            {
                float best = limit;
                for (int a = Mathf.FloorToInt((x - limit) / Cell); a <= Mathf.FloorToInt((x + limit) / Cell); a++)
                for (int b = Mathf.FloorToInt((z - limit) / Cell); b <= Mathf.FloorToInt((z + limit) / Cell); b++)
                {
                    if (!_grid.TryGetValue(Key(a, b), out var list)) continue;
                    foreach ((Vector2 lo, Vector2 hi) in list)
                    {
                        float dx = x - Mathf.Clamp(x, lo.x, hi.x), dz = z - Mathf.Clamp(z, lo.y, hi.y);
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d < best) best = d;
                    }
                }
                return best;
            }
        }

        private static void Cover(MapLayout map, Numbers n, List<Vector3> open)
        {
            Rects cover = new Rects();
            List<Prop> pieces = map.props.Where(IsCover).ToList();
            foreach (Prop p in pieces) cover.Add(new Vector2(p.min.x, p.min.z), new Vector2(p.max.x, p.max.z));
            n.coverPieces = pieces.Count;
            List<float> all = new List<float>(open.Count);
            int w5 = 0, w7 = 0, street = 0, street5 = 0, block5 = 0;
            foreach (Vector3 p in open)
            {
                float d = cover.Nearest(p.x, p.z, 20f);
                all.Add(d);
                if (d <= 5f) w5++;
                if (d <= 7f) w7++;
                if (MapLayout.OnStreet(p.x, p.z))
                {
                    street++;
                    if (d <= 5f) street5++;
                }
                else if (d <= 5f) block5++;
            }
            n.samples = open.Count;
            n.streetSamples = street;
            n.coverWithin5 = Share(w5, open.Count);
            n.coverWithin7 = Share(w7, open.Count);
            n.streetWithin5 = Share(street5, street);
            n.blockWithin5 = Share(block5, open.Count - street);
            n.coverMean = all.Count > 0 ? all.Average() : 0f;
            n.coverP90 = Percentile(all, 0.9f);

            // Along every street segment, junction to junction: the gaps between one piece of cover and the next
            List<float> gaps = new List<float>();
            for (int s = 0; s <= MapLayout.Blocks; s++)
            for (int b = 0; b < MapLayout.Blocks; b++)
            for (int axis = 0; axis < 2; axis++)
            {
                bool alongZ = axis == 0;
                float street0 = MapLayout.StreetCenter(s), a0 = MapLayout.BlockMin(b) - MapLayout.StreetWidth * 0.5f, a1 = MapLayout.BlockMin(b) + MapLayout.BlockSize + MapLayout.StreetWidth * 0.5f;
                List<(float lo, float hi)> spans = new List<(float, float)>();
                foreach (Prop p in pieces)
                {
                    float o0 = alongZ ? p.min.x : p.min.z, o1 = alongZ ? p.max.x : p.max.z;
                    float l0 = alongZ ? p.min.z : p.min.x, l1 = alongZ ? p.max.z : p.max.x;
                    if (o1 < street0 - MapLayout.StreetWidth * 0.5f - MapLayout.Sidewalk || o0 > street0 + MapLayout.StreetWidth * 0.5f + MapLayout.Sidewalk) continue;
                    if (l1 < a0 || l0 > a1) continue;
                    spans.Add((Mathf.Max(l0, a0), Mathf.Min(l1, a1)));
                }
                spans.Sort((x, y) => x.lo.CompareTo(y.lo));
                float at = a0;
                foreach ((float lo, float hi) in spans)
                {
                    if (lo > at) gaps.Add(lo - at);
                    at = Mathf.Max(at, hi);
                }
                if (a1 > at) gaps.Add(a1 - at);
            }
            n.gapMean = gaps.Count > 0 ? gaps.Average() : 0f;
            n.gapP90 = Percentile(gaps, 0.9f);
            n.gapMax = gaps.Count > 0 ? gaps.Max() : 0f;
        }

        // ------------------------------------------------------------------ sightlines

        private static readonly Vector3[] Directions =
        {
            new Vector3(0f, 0f, 1f), new Vector3(0f, 0f, -1f), new Vector3(1f, 0f, 0f), new Vector3(-1f, 0f, 0f),
            new Vector3(0.7071f, 0f, 0.7071f), new Vector3(-0.7071f, 0f, 0.7071f), new Vector3(0.7071f, 0f, -0.7071f), new Vector3(-0.7071f, 0f, -0.7071f)
        };

        /// <summary>
        /// How far a standing fighter's eye (1.5 m) sees, every 4 m over the open ground in eight directions, until
        /// something that blocks sight; and on the streets, along the street only.
        /// </summary>
        private static void Sight(MapLayout map, Numbers n, List<Vector3> open)
        {
            List<float> all = new List<float>(), along = new List<float>();
            foreach (Vector3 p in open)
            {
                if (Mathf.Repeat(p.x, 4f) > 0.5f && Mathf.Repeat(p.x, 4f) < 3.5f) continue;
                if (Mathf.Repeat(p.z, 4f) > 0.5f && Mathf.Repeat(p.z, 4f) < 3.5f) continue;
                Vector3 eye = p + Vector3.up * Eye;
                float u = Mathf.Repeat(p.x + MapLayout.Half, MapLayout.BlockSize + MapLayout.StreetWidth);
                float v = Mathf.Repeat(p.z + MapLayout.Half, MapLayout.BlockSize + MapLayout.StreetWidth);
                bool nsStreet = u < MapLayout.StreetWidth, ewStreet = v < MapLayout.StreetWidth;
                for (int d = 0; d < Directions.Length; d++)
                {
                    float len = map.collision.Raycast(eye, Directions[d], 400f, SolidFlags.Sight, out RayHit hit) ? hit.distance : 400f;
                    all.Add(len);
                    if ((nsStreet && !ewStreet && d < 2) || (ewStreet && !nsStreet && d >= 2 && d < 4)) along.Add(len);
                }
            }
            n.sightMean = all.Count > 0 ? all.Average() : 0f;
            n.sightMedian = Percentile(all, 0.5f);
            n.sightP90 = Percentile(all, 0.9f);
            n.sightMax = all.Count > 0 ? all.Max() : 0f;
            n.sightOver60 = Share(all.Count(x => x > 60f), all.Count);
            n.streetSightMean = along.Count > 0 ? along.Average() : 0f;
            n.streetSightP90 = Percentile(along, 0.9f);
            n.streetSightMax = along.Count > 0 ? along.Max() : 0f;
            n.streetSightOver60 = Share(along.Count(x => x > 60f), along.Count);
        }

        // ------------------------------------------------------------------ climbing

        /// <summary>
        /// Low things to climb (a walkable top 0.9 to 2.7 m up, wide enough to stand on, free above), how close open
        /// ground is to one, and the roofs reachable by climbing props alone (no ladders): from the street up any
        /// chain of tops each no more than a hang's reach (hangReach) above the last and beside it.
        /// </summary>
        private static void Climb(MapLayout map, CannonSettings cfg, Numbers n, List<Vector3> open)
        {
            MapCollision c = map.collision;
            Rects climb = new Rects();
            int count = 0;
            List<Solid> tops = new List<Solid>();
            for (int i = 0; i < c.Count; i++)
            {
                Solid s = c[i];
                if ((s.flags & SolidFlags.Walkable) == 0 || s.max.y > 60f || Mathf.Abs(s.min.z) > MapLayout.Half) continue;
                if (Mathf.Min(s.max.x - s.min.x, s.max.z - s.min.z) < 1f) continue;
                tops.Add(s);
                if ((s.flags & SolidFlags.Building) != 0 || s.min.y > 0.3f || s.max.y < 0.9f || s.max.y > 2.7f) continue;
                Vector3 top = new Vector3((s.min.x + s.max.x) * 0.5f, s.max.y, (s.min.z + s.max.z) * 0.5f);
                if (c.Blocked(top, 0.4f, 1.7f, 0.05f)) continue;
                count++;
                climb.Add(new Vector2(s.min.x, s.min.z), new Vector2(s.max.x, s.max.z));
            }
            n.climbables = count;
            n.climbWithin15 = Share(open.Count(p => climb.Nearest(p.x, p.z, 16f) <= 15f), open.Count);

            // Breadth first over the tops, from those a fighter on the street can get onto
            float reach = cfg.hangReach.y, wallClimb = 2.7f;
            bool[] seen = new bool[tops.Count];
            Queue<int> q = new Queue<int>();
            for (int i = 0; i < tops.Count; i++)
                if (tops[i].min.y < 0.3f && tops[i].max.y <= wallClimb && (tops[i].flags & SolidFlags.Building) == 0)
                {
                    seen[i] = true;
                    q.Enqueue(i);
                }
            while (q.Count > 0)
            {
                Solid a = tops[q.Dequeue()];
                for (int i = 0; i < tops.Count; i++)
                {
                    if (seen[i]) continue;
                    Solid b = tops[i];
                    if (b.max.y - a.max.y > reach) continue;
                    float gx = Mathf.Max(0f, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x));
                    float gz = Mathf.Max(0f, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));
                    if (gx > 0.8f || gz > 0.8f) continue;
                    seen[i] = true;
                    q.Enqueue(i);
                }
            }
            for (int i = 0; i < tops.Count; i++)
                if (seen[i] && (tops[i].flags & SolidFlags.Building) != 0) n.roofsByProps++;
        }

        // ------------------------------------------------------------------ landmarks

        private static readonly string[] LandmarkNames = { "clock tower", "tower crane", "sign pylon", "gate arch", "obelisk", "billboard" };

        /// <summary>The named places' landmarks, the monuments (statues, fountains), and how near open ground is to one of either.</summary>
        private static void Landmarks(MapLayout map, Numbers n, List<Vector3> open)
        {
            Rects marks = new Rects();
            foreach (Prop p in map.props)
            {
                if (p.kind == PropKind.Landmark)
                {
                    n.landmarks++;
                    MapPlace place = map.PlaceAt((p.min.x + p.max.x) * 0.5f, (p.min.z + p.max.z) * 0.5f);
                    n.landmarkList.Add($"{LandmarkNames[Mathf.Min(p.colour, LandmarkNames.Length - 1)]} {p.max.y:0} m ({(place != null ? place.name : "street")})");
                }
                else if (p.kind == PropKind.Statue || p.kind == PropKind.Fountain) n.monuments++;
                else continue;
                marks.Add(new Vector2(p.min.x, p.min.z), new Vector2(p.max.x, p.max.z));
            }
            n.landmarkWithin30 = Share(open.Count(p => marks.Nearest(p.x, p.z, 31f) <= 30f), open.Count);
        }

        // ------------------------------------------------------------------ report

        private static float Share(int part, int whole) => whole > 0 ? 100f * part / whole : 0f;

        private static float Percentile(List<float> values, float p)
        {
            if (values.Count == 0) return 0f;
            List<float> sorted = values.OrderBy(x => x).ToList();
            return sorted[Mathf.Clamp(Mathf.RoundToInt(p * (sorted.Count - 1)), 0, sorted.Count - 1)];
        }

        /// <summary>The two layouts side by side, then each one's lanes per block (rows north to south).</summary>
        public static void Report(StringBuilder log, Numbers a, Numbers b)
        {
            void Row(string name, string x, string y) => log.AppendLine($"  {name,-58} {x,14} {y,14}");
            log.AppendLine($"  {"",-58} {a.label,14} {b.label,14}");
            Row("buildings (12 m or taller)", $"{a.buildings} ({a.tall})", $"{b.buildings} ({b.tall})");
            Row("props / solids", $"{a.props} / {a.solids}", $"{b.props} / {b.solids}");
            Row("loot spots (street-level ones in a prop)", $"{a.lootSpots} ({a.spotsBlocked})", $"{b.lootSpots} ({b.spotsBlocked})");
            Row("roof ladders", $"{a.ladders}", $"{b.ladders}");
            Row("LANES: ordinary blocks with 3+ lanes both ways", LaneCount(a), LaneCount(b));
            Row("  mean lanes through an ordinary block (N-S / E-W)", LaneMean(a), LaneMean(b));
            Row("COVER: pieces", $"{a.coverPieces}", $"{b.coverPieces}");
            Row("  open ground within 5 m of cover (all / streets / blocks)", $"{a.coverWithin5:0}/{a.streetWithin5:0}/{a.blockWithin5:0}%", $"{b.coverWithin5:0}/{b.streetWithin5:0}/{b.blockWithin5:0}%");
            Row("  open ground within 7 m of cover", $"{a.coverWithin7:0}%", $"{b.coverWithin7:0}%");
            Row("  distance to cover, mean / 90th percentile (m)", $"{a.coverMean:0.0} / {a.coverP90:0.0}", $"{b.coverMean:0.0} / {b.coverP90:0.0}");
            Row("  gaps between cover along streets, mean / p90 / max (m)", $"{a.gapMean:0} / {a.gapP90:0} / {a.gapMax:0}", $"{b.gapMean:0} / {b.gapP90:0} / {b.gapMax:0}");
            Row("SIGHTLINES (eye 1.5 m, 8 ways): mean / median / p90 (m)", $"{a.sightMean:0} / {a.sightMedian:0} / {a.sightP90:0}", $"{b.sightMean:0} / {b.sightMedian:0} / {b.sightP90:0}");
            Row("  longer than 60 m", $"{a.sightOver60:0}%", $"{b.sightOver60:0}%");
            Row("  along the streets: mean / p90 / max (m)", $"{a.streetSightMean:0} / {a.streetSightP90:0} / {a.streetSightMax:0}", $"{b.streetSightMean:0} / {b.streetSightP90:0} / {b.streetSightMax:0}");
            Row("  along the streets, longer than 60 m", $"{a.streetSightOver60:0}%", $"{b.streetSightOver60:0}%");
            Row("CLIMBING: low props to climb (0.9-2.7 m)", $"{a.climbables}", $"{b.climbables}");
            Row("  open ground within 15 m of one", $"{a.climbWithin15:0}%", $"{b.climbWithin15:0}%");
            Row("  roofs reached by climbing props (no ladder)", $"{a.roofsByProps}", $"{b.roofsByProps}");
            Row("LANDMARKS: place landmarks / monuments", $"{a.landmarks} / {a.monuments}", $"{b.landmarks} / {b.monuments}");
            Row("  open ground within 30 m of one", $"{a.landmarkWithin30:0}%", $"{b.landmarkWithin30:0}%");
            foreach (Numbers x in new[] { a, b })
            {
                log.AppendLine($"  lanes per block, {x.label} (north-south/east-west; rows north to south, places in capitals):");
                for (int j = MapLayout.Blocks - 1; j >= 0; j--)
                {
                    StringBuilder line = new StringBuilder("    ");
                    for (int i = 0; i < MapLayout.Blocks; i++)
                    {
                        int k = j * MapLayout.Blocks + i;
                        string tag = x.blockName[k] == "block" ? "" : x.blockName[k].Split(' ')[0].Substring(0, Math.Min(4, x.blockName[k].Split(' ')[0].Length));
                        line.Append($"{x.lanesNS[k]}/{x.lanesEW[k]} {tag,-4}  ");
                    }
                    log.AppendLine(line.ToString());
                }
            }
            if (b.landmarkList.Count > 0) log.AppendLine("  landmarks (" + b.label + "): " + string.Join(", ", b.landmarkList));
        }

        private static IEnumerable<int> Ordinary(Numbers n) => Enumerable.Range(0, n.blockName.Length).Where(k => n.blockName[k] == "block");

        private static string LaneCount(Numbers n) => $"{Ordinary(n).Count(k => n.lanesNS[k] >= 3 && n.lanesEW[k] >= 3)} of {Ordinary(n).Count()}";

        private static string LaneMean(Numbers n) =>
            Ordinary(n).Any() ? $"{Ordinary(n).Average(k => n.lanesNS[k]):0.0} / {Ordinary(n).Average(k => n.lanesEW[k]):0.0}" : "-";
    }
}
