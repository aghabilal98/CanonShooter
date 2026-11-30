using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Street-level walkability on a 2 m grid and an A* path finder over it, for bots. Built once from the map's
    /// solids (a cell is open when a fighter can stand there at street level). Paths are smoothed by line of sight
    /// over the grid, so bots walk straight lines round corners instead of zigzags. Roofs are not on the grid: a bot
    /// up there walks to the edge and drops (no fall damage).
    /// </summary>
    public sealed class NavGrid
    {
        public readonly float minX, minZ, cell;
        public readonly int cols, rows;
        private readonly bool[] _open;

        // A* scratch, reused by every search (the authority runs one search at a time)
        private readonly float[] _g;
        private readonly int[] _parent;
        private readonly int[] _seen;
        private readonly bool[] _closed;
        private int _search;
        private readonly List<int> _heap = new List<int>(512);
        private readonly float[] _f;

        public NavGrid(MapCollision map, float x0, float z0, float x1, float z1, float cellSize, float stepHeight)
        {
            minX = x0;
            minZ = z0;
            cell = cellSize;
            cols = Mathf.CeilToInt((x1 - x0) / cellSize);
            rows = Mathf.CeilToInt((z1 - z0) / cellSize);
            int n = cols * rows;
            _open = new bool[n];
            _g = new float[n];
            _f = new float[n];
            _parent = new int[n];
            _seen = new int[n];
            _closed = new bool[n];
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                Vector3 p = CellCenter(c, r);
                _open[r * cols + c] = !map.Blocked(p, 0.55f, 1.7f, stepHeight);
            }
        }

        public Vector3 CellCenter(int c, int r) => new Vector3(minX + (c + 0.5f) * cell, 0f, minZ + (r + 0.5f) * cell);

        public bool CellOf(Vector3 p, out int c, out int r)
        {
            c = Mathf.FloorToInt((p.x - minX) / cell);
            r = Mathf.FloorToInt((p.z - minZ) / cell);
            return c >= 0 && c < cols && r >= 0 && r < rows;
        }

        public bool IsOpen(int c, int r) => c >= 0 && c < cols && r >= 0 && r < rows && _open[r * cols + c];

        public bool IsOpen(Vector3 p) => CellOf(p, out int c, out int r) && _open[r * cols + c];

        /// <summary>The nearest open cell to a point within a few cells (for bots on a crate or a roof edge).</summary>
        public bool NearestOpen(Vector3 p, out int c, out int r, int radius = 4)
        {
            CellOf(p, out int c0, out int r0);
            for (int d = 0; d <= radius; d++)
            for (int dr = -d; dr <= d; dr++)
            for (int dc = -d; dc <= d; dc++)
            {
                if (Mathf.Max(Mathf.Abs(dr), Mathf.Abs(dc)) != d) continue;
                if (IsOpen(c0 + dc, r0 + dr)) { c = c0 + dc; r = r0 + dr; return true; }
            }
            c = r = -1;
            return false;
        }

        /// <summary>True when the straight line between two street-level points crosses only open cells.</summary>
        public bool Walkable(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            d.y = 0f;
            float len = d.magnitude;
            int steps = Mathf.Max(1, Mathf.CeilToInt(len / (cell * 0.5f)));
            for (int i = 0; i <= steps; i++)
                if (!IsOpen(a + d * (i / (float)steps))) return false;
            return true;
        }

        /// <summary>
        /// A* from one point to another; fills <paramref name="path"/> with smoothed waypoints (the goal last).
        /// Gives up after <paramref name="maxExpand"/> cells, so one search never stalls a tick.
        /// </summary>
        public bool FindPath(Vector3 from, Vector3 to, List<Vector3> path, int maxExpand = 6000)
        {
            path.Clear();
            if (!NearestOpen(from, out int sc, out int sr) || !NearestOpen(to, out int gc, out int gr)) return false;
            int start = sr * cols + sc, goal = gr * cols + gc;
            if (++_search == int.MaxValue) { System.Array.Clear(_seen, 0, _seen.Length); _search = 1; }
            _heap.Clear();
            Visit(start, -1, 0f, gc, gr);
            int expanded = 0;
            bool found = false;
            while (_heap.Count > 0 && expanded < maxExpand)
            {
                int cur = Pop();
                if (_closed[cur]) continue;
                _closed[cur] = true;
                expanded++;
                if (cur == goal) { found = true; break; }
                int cc = cur % cols, cr = cur / cols;
                for (int dr = -1; dr <= 1; dr++)
                for (int dc = -1; dc <= 1; dc++)
                {
                    if (dr == 0 && dc == 0) continue;
                    int nc = cc + dc, nr = cr + dr;
                    if (!IsOpen(nc, nr)) continue;
                    // No corner cutting past a blocked cell
                    if (dr != 0 && dc != 0 && (!IsOpen(cc + dc, cr) || !IsOpen(cc, cr + dr))) continue;
                    int n = nr * cols + nc;
                    if (_seen[n] == _search && _closed[n]) continue;
                    float g = _g[cur] + (dr != 0 && dc != 0 ? 1.4142f : 1f);
                    if (_seen[n] == _search && g >= _g[n]) continue;
                    Visit(n, cur, g, gc, gr);
                }
            }
            if (!found) return false;

            // Walk back, then keep only the corners a straight walk cannot skip
            _raw.Clear();
            for (int k = goal; k != -1; k = _parent[k]) _raw.Add(CellCenter(k % cols, k / cols));
            _raw.Reverse();
            _raw[_raw.Count - 1] = new Vector3(to.x, 0f, to.z);
            Vector3 anchor = new Vector3(from.x, 0f, from.z);
            int idx = 0;
            while (idx < _raw.Count - 1)
            {
                int far = idx + 1;
                for (int k = _raw.Count - 1; k > idx + 1; k--)
                    if (Walkable(anchor, _raw[k])) { far = k; break; }
                path.Add(_raw[far]);
                anchor = _raw[far];
                idx = far;
            }
            if (path.Count == 0) path.Add(new Vector3(to.x, 0f, to.z));
            return true;
        }

        private readonly List<Vector3> _raw = new List<Vector3>(256);

        private void Visit(int n, int parent, float g, int gc, int gr)
        {
            _seen[n] = _search;
            _closed[n] = false;
            _g[n] = g;
            _parent[n] = parent;
            int dc = Mathf.Abs(n % cols - gc), dr = Mathf.Abs(n / cols - gr);
            _f[n] = g + Mathf.Max(dc, dr) + 0.4142f * Mathf.Min(dc, dr);
            Push(n);
        }

        private void Push(int n)
        {
            _heap.Add(n);
            int i = _heap.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (_f[_heap[p]] <= _f[_heap[i]]) break;
                int t = _heap[p]; _heap[p] = _heap[i]; _heap[i] = t;
                i = p;
            }
        }

        private int Pop()
        {
            int top = _heap[0];
            int last = _heap[_heap.Count - 1];
            _heap.RemoveAt(_heap.Count - 1);
            if (_heap.Count > 0)
            {
                _heap[0] = last;
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < _heap.Count && _f[_heap[l]] < _f[_heap[m]]) m = l;
                    if (r < _heap.Count && _f[_heap[r]] < _f[_heap[m]]) m = r;
                    if (m == i) break;
                    int t = _heap[m]; _heap[m] = _heap[i]; _heap[i] = t;
                    i = m;
                }
            }
            return top;
        }
    }
}
