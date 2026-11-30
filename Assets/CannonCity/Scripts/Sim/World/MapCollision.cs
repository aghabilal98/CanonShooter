using System;
using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>What a solid stops. Hedges stop feet and eyes but not bullets; a canopy is only something to stand on.</summary>
    [Flags]
    public enum SolidFlags : byte
    {
        None = 0,
        /// <summary>Fighters cannot walk through it.</summary>
        Move = 1,
        /// <summary>Bullets, grenades and blasts stop at it.</summary>
        Shots = 2,
        /// <summary>Bots cannot see through it.</summary>
        Sight = 4,
        /// <summary>Its top can be stood on (roofs, crates, containers).</summary>
        Walkable = 8,
        Solid = Move | Shots | Sight | Walkable
    }

    /// <summary>An axis-aligned box in the map. The whole of Map 1's collision is made of these.</summary>
    public struct Solid
    {
        public Vector3 min, max;
        public SolidFlags flags;

        public Solid(Vector3 min, Vector3 max, SolidFlags flags)
        {
            this.min = min;
            this.max = max;
            this.flags = flags;
        }

        public static Solid FromCenter(Vector3 bottomCenter, Vector3 size, SolidFlags flags)
        {
            Vector3 half = new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
            return new Solid(bottomCenter - half, bottomCenter + half + new Vector3(0f, size.y, 0f), flags);
        }
    }

    public struct RayHit
    {
        public float distance;
        public Vector3 point;
        public Vector3 normal;
        public int solid;
    }

    /// <summary>
    /// The simulation's own collision world: boxes in a uniform grid, with the few queries the rules need (walls for
    /// a fighter's cylinder, ground height, rays for bullets and sight). Kept apart from Unity's physics so the rules
    /// run the same headless on a server, a predicting client gets the same answers as the authority, and nothing
    /// depends on colliders in the scene. Read-only once <see cref="Build"/> has run.
    /// </summary>
    public sealed class MapCollision
    {
        public const float Cell = 10f;

        private readonly List<Solid> _solids = new List<Solid>();
        private List<int>[] _grid;
        private float _originX, _originZ;
        private int _cols, _rows;
        private int[] _stamp;
        private int _stampId;

        public int Count => _solids.Count;
        public Solid this[int i] => _solids[i];
        public float MinX => _originX;
        public float MinZ => _originZ;
        public float MaxX => _originX + _cols * Cell;
        public float MaxZ => _originZ + _rows * Cell;

        public int Add(Solid s)
        {
            if (_grid != null) throw new InvalidOperationException("MapCollision is read-only after Build");
            _solids.Add(s);
            return _solids.Count - 1;
        }

        /// <summary>Puts every solid into the grid; the area must cover everything fighters can reach.</summary>
        public void Build(float minX, float minZ, float maxX, float maxZ)
        {
            _originX = minX;
            _originZ = minZ;
            _cols = Mathf.Max(1, Mathf.CeilToInt((maxX - minX) / Cell));
            _rows = Mathf.Max(1, Mathf.CeilToInt((maxZ - minZ) / Cell));
            _grid = new List<int>[_cols * _rows];
            _stamp = new int[_solids.Count];
            for (int i = 0; i < _solids.Count; i++)
            {
                Solid s = _solids[i];
                CellRange(s.min.x, s.min.z, s.max.x, s.max.z, out int c0, out int r0, out int c1, out int r1);
                for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                {
                    int k = r * _cols + c;
                    (_grid[k] ?? (_grid[k] = new List<int>(4))).Add(i);
                }
            }
        }

        private void CellRange(float x0, float z0, float x1, float z1, out int c0, out int r0, out int c1, out int r1)
        {
            c0 = Mathf.Clamp(Mathf.FloorToInt((x0 - _originX) / Cell), 0, _cols - 1);
            r0 = Mathf.Clamp(Mathf.FloorToInt((z0 - _originZ) / Cell), 0, _rows - 1);
            c1 = Mathf.Clamp(Mathf.FloorToInt((x1 - _originX) / Cell), 0, _cols - 1);
            r1 = Mathf.Clamp(Mathf.FloorToInt((z1 - _originZ) / Cell), 0, _rows - 1);
        }

        private int NextStamp()
        {
            if (++_stampId == int.MaxValue)
            {
                Array.Clear(_stamp, 0, _stamp.Length);
                _stampId = 1;
            }
            return _stampId;
        }

        /// <summary>Calls <paramref name="visit"/> once for every solid whose grid cells touch the rectangle.</summary>
        public void Query(float x0, float z0, float x1, float z1, List<int> results)
        {
            results.Clear();
            if (_grid == null) return;
            int stamp = NextStamp();
            CellRange(x0, z0, x1, z1, out int c0, out int r0, out int c1, out int r1);
            for (int r = r0; r <= r1; r++)
            for (int c = c0; c <= c1; c++)
            {
                List<int> list = _grid[r * _cols + c];
                if (list == null) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    int s = list[i];
                    if (_stamp[s] == stamp) continue;
                    _stamp[s] = stamp;
                    results.Add(s);
                }
            }
        }

        private readonly List<int> _scratch = new List<int>(32);

        /// <summary>
        /// The highest walkable top under a circle that is no higher than <paramref name="maxY"/>; 0 (the street) when
        /// there is none. The circle is usually smaller than the fighter, so nobody stands on a sliver of edge.
        /// </summary>
        public float GroundHeight(float x, float z, float radius, float maxY)
        {
            float best = 0f;
            Query(x - radius, z - radius, x + radius, z + radius, _scratch);
            for (int i = 0; i < _scratch.Count; i++)
            {
                Solid s = _solids[_scratch[i]];
                if ((s.flags & SolidFlags.Walkable) == 0 || s.max.y > maxY || s.max.y <= best) continue;
                if (x + radius < s.min.x || x - radius > s.max.x || z + radius < s.min.z || z - radius > s.max.z) continue;
                best = s.max.y;
            }
            return best;
        }

        /// <summary>
        /// Pushes a standing cylinder (feet at pos.y) out of every solid that blocks movement and overlaps it above
        /// step height. Solids whose top is within a step of the feet are floor, not wall. True when it moved.
        /// </summary>
        public bool ResolveCylinder(ref Vector3 pos, float radius, float height, float stepHeight)
        {
            bool moved = false;
            for (int pass = 0; pass < 3; pass++)
            {
                bool any = false;
                Query(pos.x - radius, pos.z - radius, pos.x + radius, pos.z + radius, _scratch);
                for (int i = 0; i < _scratch.Count; i++)
                {
                    Solid s = _solids[_scratch[i]];
                    if ((s.flags & SolidFlags.Move) == 0) continue;
                    if (s.max.y <= pos.y + stepHeight || s.min.y >= pos.y + height) continue;
                    float cx = Mathf.Clamp(pos.x, s.min.x, s.max.x);
                    float cz = Mathf.Clamp(pos.z, s.min.z, s.max.z);
                    float dx = pos.x - cx, dz = pos.z - cz;
                    float d2 = dx * dx + dz * dz;
                    if (d2 >= radius * radius) continue;
                    if (d2 > 1e-8f)
                    {
                        float d = Mathf.Sqrt(d2);
                        float push = radius - d;
                        pos.x += dx / d * push;
                        pos.z += dz / d * push;
                    }
                    else
                    {
                        // Centre inside the box: out through the nearest face
                        float left = pos.x - s.min.x, right = s.max.x - pos.x, back = pos.z - s.min.z, front = s.max.z - pos.z;
                        float m = Mathf.Min(Mathf.Min(left, right), Mathf.Min(back, front));
                        if (m == left) pos.x = s.min.x - radius;
                        else if (m == right) pos.x = s.max.x + radius;
                        else if (m == back) pos.z = s.min.z - radius;
                        else pos.z = s.max.z + radius;
                    }
                    any = true;
                }
                moved |= any;
                if (!any) break;
            }
            return moved;
        }

        /// <summary>True when a standing cylinder at <paramref name="pos"/> overlaps a wall (above step height).</summary>
        public bool Blocked(Vector3 pos, float radius, float height, float stepHeight)
        {
            Query(pos.x - radius, pos.z - radius, pos.x + radius, pos.z + radius, _scratch);
            for (int i = 0; i < _scratch.Count; i++)
            {
                Solid s = _solids[_scratch[i]];
                if ((s.flags & SolidFlags.Move) == 0) continue;
                if (s.max.y <= pos.y + stepHeight || s.min.y >= pos.y + height) continue;
                float cx = Mathf.Clamp(pos.x, s.min.x, s.max.x);
                float cz = Mathf.Clamp(pos.z, s.min.z, s.max.z);
                float dx = pos.x - cx, dz = pos.z - cz;
                if (dx * dx + dz * dz < radius * radius) return true;
            }
            return false;
        }

        /// <summary>The first solid with any of <paramref name="mask"/> along a ray, within <paramref name="maxDistance"/>.</summary>
        public bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, SolidFlags mask, out RayHit hit)
        {
            hit = default;
            hit.distance = maxDistance;
            hit.solid = -1;
            if (_grid == null || maxDistance <= 0f) return false;
            float len = direction.magnitude;
            if (len < 1e-6f) return false;
            Vector3 dir = direction / len;

            // Walk the grid cells the ray crosses in xz (Amanatides and Woo); stop once the best hit is behind us
            float ox = origin.x - _originX, oz = origin.z - _originZ;
            int c = Mathf.FloorToInt(ox / Cell), r = Mathf.FloorToInt(oz / Cell);
            int stepC = dir.x > 0f ? 1 : -1, stepR = dir.z > 0f ? 1 : -1;
            float tDeltaC = Mathf.Abs(dir.x) > 1e-6f ? Cell / Mathf.Abs(dir.x) : float.MaxValue;
            float tDeltaR = Mathf.Abs(dir.z) > 1e-6f ? Cell / Mathf.Abs(dir.z) : float.MaxValue;
            float tMaxC = Mathf.Abs(dir.x) > 1e-6f ? ((dir.x > 0f ? (c + 1) * Cell - ox : ox - c * Cell) / Mathf.Abs(dir.x)) : float.MaxValue;
            float tMaxR = Mathf.Abs(dir.z) > 1e-6f ? ((dir.z > 0f ? (r + 1) * Cell - oz : oz - r * Cell) / Mathf.Abs(dir.z)) : float.MaxValue;
            int stamp = NextStamp();
            bool found = false;
            float tCell = 0f;
            for (int guard = 0; guard < 256; guard++)
            {
                if (c >= 0 && c < _cols && r >= 0 && r < _rows)
                {
                    List<int> list = _grid[r * _cols + c];
                    if (list != null)
                        for (int i = 0; i < list.Count; i++)
                        {
                            int si = list[i];
                            if (_stamp[si] == stamp) continue;
                            _stamp[si] = stamp;
                            Solid s = _solids[si];
                            if ((s.flags & mask) == 0) continue;
                            if (RayBox(origin, dir, s.min, s.max, out float t, out Vector3 n) && t < hit.distance)
                            {
                                hit.distance = t;
                                hit.normal = n;
                                hit.solid = si;
                                found = true;
                            }
                        }
                }
                else if ((c < 0 && stepC < 0) || (c >= _cols && stepC > 0) || (r < 0 && stepR < 0) || (r >= _rows && stepR > 0))
                    break;
                float tNext = Mathf.Min(tMaxC, tMaxR);
                if (found && hit.distance <= tNext) break;
                tCell = tNext;
                if (tCell > maxDistance) break;
                if (tMaxC < tMaxR) { tMaxC += tDeltaC; c += stepC; }
                else { tMaxR += tDeltaR; r += stepR; }
            }
            if (found) hit.point = origin + dir * hit.distance;
            return found;
        }

        /// <summary>True when nothing with <paramref name="mask"/> lies between two points.</summary>
        public bool LineClear(Vector3 a, Vector3 b, SolidFlags mask)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            return len < 1e-4f || !Raycast(a, d, len, mask, out _);
        }

        /// <summary>Slab test; a ray starting inside a box hits it at distance 0.</summary>
        public static bool RayBox(Vector3 o, Vector3 d, Vector3 min, Vector3 max, out float t, out Vector3 normal)
        {
            float tMin = 0f, tMax = float.MaxValue;
            int axis = -1;
            float sign = 0f;
            for (int a = 0; a < 3; a++)
            {
                float oa = o[a], da = d[a], mn = min[a], mx = max[a];
                if (Mathf.Abs(da) < 1e-8f)
                {
                    if (oa < mn || oa > mx) { t = 0f; normal = default; return false; }
                    continue;
                }
                float inv = 1f / da;
                float t1 = (mn - oa) * inv, t2 = (mx - oa) * inv;
                float s = -1f;
                if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; s = 1f; }
                if (t1 > tMin) { tMin = t1; axis = a; sign = s; }
                if (t2 < tMax) tMax = t2;
                if (tMin > tMax) { t = 0f; normal = default; return false; }
            }
            t = tMin;
            normal = Vector3.zero;
            if (axis >= 0) normal[axis] = sign;
            else normal = -d.normalized;
            return true;
        }
    }
}
