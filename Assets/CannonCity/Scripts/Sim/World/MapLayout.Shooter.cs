using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Session 15's layout pass on Map 1, by shooter level-design rules (owner, session 4: big shooters for inspiration,
    /// nothing copied):
    /// - three lanes through every ordinary block each way: eight lots round a courtyard, cut by two alleys each way
    ///   (the flanks) and a passage through the middle of each side (the middle lane), all meeting at the courtyard;
    /// - cover every 8 to 10 m: along the kerbs, in the alleys and passages, round the courtyard's edge;
    /// - long sightlines broken: a monument on every junction, a truck parked in a lane half way along every street;
    /// - landmarks to find your way by: one per named place (in their own builders), a centrepiece in every courtyard,
    ///   a monument at every junction;
    /// - low climbable props: crate stacks against low roofs, sheds in open yards, containers and kiosks.
    /// Every block and street segment draws from its own random numbers, so changing one leaves the rest alone.
    /// </summary>
    public sealed partial class MapLayout
    {
        /// <summary>Width of the passage through a side lot (the middle lane), wide enough for cover and two fighters.</summary>
        private const float PassageWidth = 5f;
        /// <summary>A stack of two crates: 2.2 m, a ledge to hang from (hangReach) and a step up to a low roof.</summary>
        private static readonly Vector3 CrateStack = new Vector3(1.2f, 2.2f, 1.2f);

        private static MatchRandom BlockRandom(int i, int j) => new MatchRandom(LayoutSeed ^ ((ulong)(i * Blocks + j + 1) * 0x9E3779B97F4A7C15UL));

        private static MatchRandom StreetRandom(int k) => new MatchRandom(LayoutSeed ^ 0x57EE7UL ^ ((ulong)(k + 1) * 0xD1B54A32D192ED03UL));

        /// <summary>A lot seen from its street: u runs along the street, v from the building line in towards the courtyard.</summary>
        private struct Lot
        {
            public Vector2 min, max, inward;

            public Lot(float x0, float z0, float x1, float z1, Vector2 inward)
            {
                min = new Vector2(x0, z0);
                max = new Vector2(x1, z1);
                this.inward = inward;
            }

            private bool AlongZ => inward.x != 0f;
            public float Width => AlongZ ? max.y - min.y : max.x - min.x;
            public float Depth => AlongZ ? max.x - min.x : max.y - min.y;

            public Vector2 At(float u, float v)
            {
                if (inward.y > 0f) return new Vector2(min.x + u, min.y + v);
                if (inward.y < 0f) return new Vector2(min.x + u, max.y - v);
                if (inward.x > 0f) return new Vector2(min.x + v, min.y + u);
                return new Vector2(max.x - v, min.y + u);
            }

            /// <summary>The world rectangle u0..u1 by v0..v1, as min and max corners.</summary>
            public void Rect(float u0, float u1, float v0, float v1, out Vector2 a, out Vector2 b)
            {
                Vector2 p = At(u0, v0), q = At(u1, v1);
                a = Vector2.Min(p, q);
                b = Vector2.Max(p, q);
            }
        }

        private void LotBuilding(Lot lot, float u0, float u1, float v0, float v1, float height, BuildingStyle? style = null)
        {
            lot.Rect(u0, u1, v0, v1, out Vector2 a, out Vector2 b);
            AddBuilding(a.x, a.y, b.x, b.y, height, style ?? StyleFor(height));
        }

        private void LotProp(Lot lot, PropKind kind, float u0, float u1, float v0, float v1, float height, SolidFlags flags, float y = 0f, byte colour = 0)
        {
            lot.Rect(u0, u1, v0, v1, out Vector2 a, out Vector2 b);
            AddProp(kind, new Vector3(a.x, y, a.y), new Vector3(b.x, y + height, b.y), flags, colour);
        }

        private static BuildingStyle StyleFor(float h) => h > 22f ? BuildingStyle.Tower : (h < 12f ? BuildingStyle.House : BuildingStyle.Shop);

        private float Height(Vector2 range) => Mathf.Round(_rng.Range(range.x, range.y));

        // ------------------------------------------------------------------ blocks

        /// <summary>
        /// An ordinary block: corner lots (towers on the outer ring, GDD), side lots split by a passage or left as an
        /// open yard, an alley between each corner and side lot, and the courtyard in the middle with cover round its
        /// edge and a centrepiece to know the block by. Three ways through it each way, joined at the courtyard.
        /// </summary>
        private void ShooterBlock(Vector2 min, Vector2 max, int ring, int index)
        {
            float bx0 = min.x + Sidewalk, bx1 = max.x - Sidewalk, bz0 = min.y + Sidewalk, bz1 = max.y - Sidewalk;
            // GDD: alleys 3 to 5 m wide; these keep room beside a dumpster for two fighters (and the bots' 2 m grid)
            float alley = _rng.Range(4.5f, 5f);
            float dx = Mathf.Round(_rng.Range(14f, 18f)), dz = Mathf.Round(_rng.Range(14f, 18f));
            // Lot edges each way: building line | corner | alley | middle | alley | corner | building line
            float[] xs = { bx0, bx0 + dx, bx0 + dx + alley, bx1 - dx - alley, bx1 - dx, bx1 };
            float[] zs = { bz0, bz0 + dz, bz0 + dz + alley, bz1 - dz - alley, bz1 - dz, bz1 };
            Vector2 tall = ring >= 2 ? new Vector2(16f, 34f) : new Vector2(9f, 20f);
            Vector2 low = ring >= 2 ? new Vector2(7f, 15f) : new Vector2(4.5f, 11f);

            for (int cx = 0; cx < 2; cx++)
            for (int cz = 0; cz < 2; cz++)
            {
                float h = Height(tall);
                AddBuilding(xs[cx * 4], zs[cz * 4], xs[cx * 4 + 1], zs[cz * 4 + 1], h, StyleFor(h));
            }
            int yards = 0;
            SideLot(new Lot(xs[2], zs[0], xs[3], zs[1], Vector2.up), low, ref yards);
            SideLot(new Lot(xs[2], zs[4], xs[3], zs[5], Vector2.down), low, ref yards);
            SideLot(new Lot(xs[0], zs[2], xs[1], zs[3], Vector2.right), low, ref yards);
            SideLot(new Lot(xs[4], zs[2], xs[5], zs[3], Vector2.left), low, ref yards);

            // The flanking alleys, each between a corner lot and a side lot, from the street to the courtyard
            Alley(new Lot(xs[1], zs[0], xs[2], zs[1], Vector2.up));
            Alley(new Lot(xs[3], zs[0], xs[4], zs[1], Vector2.up));
            Alley(new Lot(xs[1], zs[4], xs[2], zs[5], Vector2.down));
            Alley(new Lot(xs[3], zs[4], xs[4], zs[5], Vector2.down));
            Alley(new Lot(xs[0], zs[1], xs[1], zs[2], Vector2.right));
            Alley(new Lot(xs[0], zs[3], xs[1], zs[4], Vector2.right));
            Alley(new Lot(xs[4], zs[1], xs[5], zs[2], Vector2.left));
            Alley(new Lot(xs[4], zs[3], xs[5], zs[4], Vector2.left));

            Courtyard(xs[2], zs[2], xs[3], zs[3], alley, index);

            // One loot spot on each sidewalk
            AddSpot(_rng.Range(bx0 + 6f, bx1 - 6f), min.y + 1.5f, 0);
            AddSpot(_rng.Range(bx0 + 6f, bx1 - 6f), max.y - 1.5f, 0);
            AddSpot(min.x + 1.5f, _rng.Range(bz0 + 6f, bz1 - 6f), 0);
            AddSpot(max.x - 1.5f, _rng.Range(bz0 + 6f, bz1 - 6f), 0);
        }

        /// <summary>
        /// A side lot: two low buildings either side of a passage through to the courtyard (the middle lane), or now
        /// and then (two a block at most) an open yard with a shed that crates lead up onto.
        /// </summary>
        private void SideLot(Lot lot, Vector2 heights, ref int yards)
        {
            float w = lot.Width, d = lot.Depth;
            if (yards < 2 && _rng.Chance(0.3f))
            {
                yards++;
                Yard(lot);
                return;
            }
            float half = (w - PassageWidth) * 0.5f;
            float m = w * 0.5f + _rng.Range(-1f, 1f) * Mathf.Max(0f, Mathf.Min(2f, half - 6f));
            float p0 = m - PassageWidth * 0.5f, p1 = m + PassageWidth * 0.5f;
            float h0 = Height(heights), h1 = Height(heights);
            LotBuilding(lot, 0f, p0, 0f, d, h0);
            LotBuilding(lot, p1, w, 0f, d, h1);
            // Cover half way along the passage, against one wall
            bool left = _rng.Chance(0.5f);
            float v = d * _rng.Range(0.4f, 0.6f);
            if (_rng.Chance(0.6f)) LotProp(lot, PropKind.Dumpster, left ? p0 : p1 - 1.1f, left ? p0 + 1.1f : p1, v - 1f, v + 1f, 1.4f, SolidFlags.Solid, 0f, (byte)_rng.Range(0, 3));
            else LotProp(lot, PropKind.Crate, left ? p0 : p1 - 1.1f, left ? p0 + 1.1f : p1, v - 0.55f, v + 0.55f, 1.1f, SolidFlags.Solid, 0f, (byte)_rng.Range(0, 4));
            // A low roof gets a crate stack against its wall at the courtyard end: a way up (hangReach from 2.2 m)
            float reach = CrateStack.y + CannonSettings.Current.hangReach.y - 0.1f;
            if (h0 <= reach) LotProp(lot, PropKind.Crate, p0, p0 + CrateStack.x, d - 2.6f, d - 2.6f + CrateStack.z, CrateStack.y, SolidFlags.Solid, 0f, 2);
            else if (h1 <= reach) LotProp(lot, PropKind.Crate, p1 - CrateStack.x, p1, d - 2.6f, d - 2.6f + CrateStack.z, CrateStack.y, SolidFlags.Solid, 0f, 2);
        }

        /// <summary>
        /// An open yard, the middle lane at its widest: garden walls down both sides keep it apart from the alleys (and
        /// can be climbed), a shed at the back with crates up onto its roof, a parked car and a low wall for cover.
        /// </summary>
        private void Yard(Lot lot)
        {
            float w = lot.Width, d = lot.Depth;
            const float garden = 0.4f, gardenHeight = 2.1f;
            byte brick = (byte)_rng.Range(0, 3);
            LotProp(lot, PropKind.Wall, 0f, garden, 0f, d, gardenHeight, SolidFlags.Solid, 0f, brick);
            LotProp(lot, PropKind.Wall, w - garden, w, 0f, d, gardenHeight, SolidFlags.Solid, 0f, brick);
            bool left = _rng.Chance(0.5f);
            const float shed = 5.5f, shedHeight = 4f;
            float s0 = left ? garden : w - garden - shed;
            LotBuilding(lot, s0, s0 + shed, d - shed - 0.5f, d - 0.5f, shedHeight, BuildingStyle.Warehouse);
            // A crate, then a stack of two, in front of the shed: street, 1.1 m, 2.2 m, the roof at 4 m
            float c0 = s0 + 1f, v0 = d - shed - 0.5f - CrateStack.z;
            LotProp(lot, PropKind.Crate, c0, c0 + CrateStack.x, v0, v0 + CrateStack.z, CrateStack.y, SolidFlags.Solid, 0f, 1);
            LotProp(lot, PropKind.Crate, c0 + CrateStack.x, c0 + CrateStack.x + 1.1f, v0 + 0.1f, v0 + 1.2f, 1.1f, SolidFlags.Solid, 0f, 3);
            // A car parked on the other side and a low wall along the street edge
            float car0 = left ? w - 3.2f : 1.1f;
            float cv = d * _rng.Range(0.35f, 0.55f);
            LotProp(lot, PropKind.Car, car0, car0 + 2.1f, cv - 2.2f, cv + 2.2f, 1.5f, SolidFlags.Solid, 0f, (byte)_rng.Range(0, 8));
            float wall = w * _rng.Range(0.3f, 0.7f);
            LotProp(lot, PropKind.Wall, wall - 1.6f, wall + 1.6f, 1.2f, 1.65f, 1.05f, SolidFlags.Solid, 0f, (byte)_rng.Range(0, 3));
            Vector2 spot = lot.At(w * 0.5f, d * 0.6f);
            AddSpot(spot.x, spot.y, 0);
        }

        /// <summary>A flanking alley from the street to the courtyard: a dumpster or crates against one wall about half way (GDD: dumpsters, fire escapes).</summary>
        private void Alley(Lot lot)
        {
            float w = lot.Width, d = lot.Depth;
            bool left = _rng.Chance(0.5f);
            float u0 = left ? 0f : w - 1.1f, v = d * _rng.Range(0.4f, 0.6f);
            float roll = _rng.Value;
            if (roll < 0.5f) LotProp(lot, PropKind.Dumpster, u0, u0 + 1.1f, v - 1f, v + 1f, 1.4f, SolidFlags.Solid, 0f, (byte)_rng.Range(0, 3));
            else if (roll < 0.8f)
            {
                // A stack and a step: a climb onto the dumpster-high crates and a ledge (2.2 m) to hang from
                LotProp(lot, PropKind.Crate, u0, u0 + 1.1f, v - 1.2f, v, CrateStack.y, SolidFlags.Solid, 0f, 2);
                LotProp(lot, PropKind.Crate, u0, u0 + 1.1f, v, v + 1.1f, 1.1f, SolidFlags.Solid, 0f, 1);
            }
            else LotProp(lot, PropKind.Crate, u0, u0 + 1.1f, v - 0.55f, v + 0.55f, 1.1f, SolidFlags.Solid, 0f, (byte)_rng.Range(0, 4));
        }

        /// <summary>
        /// The courtyard where the lanes meet: a centrepiece to know the block by (they take turns down the map), and
        /// cover round its edge every 8 to 10 m, between the flanking alleys and the middle.
        /// </summary>
        private void Courtyard(float x0, float z0, float x1, float z1, float alley, int index)
        {
            Vector2 c = new Vector2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f);
            float m = x1 - x0;
            switch (index % 5)
            {
                case 0:
                    AddPropAt(PropKind.Fountain, c.x, c.y, new Vector3(5f, 1f, 5f), SolidFlags.Solid);
                    break;
                case 1:
                    AddPropAt(PropKind.Steps, c.x, c.y, new Vector3(4.5f, 0.35f, 4.5f), SolidFlags.Walkable | SolidFlags.Shots);
                    AddPropAt(PropKind.Statue, c.x, c.y, new Vector3(1.8f, 3.8f, 1.8f), SolidFlags.Move | SolidFlags.Shots | SolidFlags.Sight | SolidFlags.Walkable, 0f, (byte)(index % 4));
                    break;
                case 2:
                    // A newsstand: a sightline breaker with a roof (2.8 m) a wall climb reaches
                    AddPropAt(PropKind.Kiosk, c.x, c.y, new Vector3(3f, 2.8f, 3f), SolidFlags.Solid, 0f, (byte)_rng.Range(0, 6));
                    break;
                case 3:
                {
                    // A container parked across the yard, a crate to step up onto it
                    bool alongX = _rng.Chance(0.5f);
                    AddPropAt(PropKind.Container, c.x, c.y, alongX ? new Vector3(6f, 2.6f, 2.5f) : new Vector3(2.5f, 2.6f, 6f), SolidFlags.Solid, 0f, (byte)_rng.Range(0, 6));
                    if (alongX) AddPropAt(PropKind.Crate, c.x - 3.6f, c.y + 0.6f, new Vector3(1.2f, 1.1f, 1.2f), SolidFlags.Solid, 0f, 1);
                    else AddPropAt(PropKind.Crate, c.x + 0.6f, c.y - 3.6f, new Vector3(1.2f, 1.1f, 1.2f), SolidFlags.Solid, 0f, 1);
                    break;
                }
                default:
                    AddPropAt(PropKind.Planter, c.x, c.y, new Vector3(3f, 0.9f, 3f), SolidFlags.Solid);
                    foreach (Vector2 t in new[] { new Vector2(-2.6f, -2.6f), new Vector2(2.6f, -2.6f), new Vector2(-2.6f, 2.6f), new Vector2(2.6f, 2.6f) })
                        AddPropAt(PropKind.Tree, c.x + t.x, c.y + t.y, new Vector3(0.7f, 4.5f, 0.7f), SolidFlags.Move | SolidFlags.Shots);
                    break;
            }
            // Two pieces of cover inside each edge, a quarter of the way in from each end
            float q = m * 0.25f, e = m * 0.5f - 1.2f;
            for (int side = 0; side < 4; side++)
            for (int k = -1; k <= 1; k += 2)
            {
                bool edgeAlongX = side < 2;
                float ex = edgeAlongX ? k * q : (side == 2 ? -e : e), ez = edgeAlongX ? (side == 0 ? -e : e) : k * q;
                CoverPiece(c.x + ex, c.y + ez, edgeAlongX);
            }
            // Loot between the cover, on two of the four sides
            int first = _rng.Range(0, 4);
            for (int k = 0; k < 2; k++)
            {
                int side = (first + k * 2) % 4;
                Vector2 at = side == 0 ? new Vector2(0f, -e + 2.5f) : side == 1 ? new Vector2(0f, e - 2.5f) : side == 2 ? new Vector2(-e + 2.5f, 0f) : new Vector2(e - 2.5f, 0f);
                AddSpot(c.x + at.x + _rng.Range(-1.5f, 1.5f), c.y + at.y + _rng.Range(-1.5f, 1.5f), 0);
            }
        }

        /// <summary>One piece of courtyard cover, lying along the edge it stands by: a planter, a low wall, crates or a dumpster.</summary>
        private void CoverPiece(float x, float z, bool alongX)
        {
            float roll = _rng.Value;
            Vector3 size;
            PropKind kind;
            byte colour = 0;
            if (roll < 0.3f) { kind = PropKind.Planter; size = new Vector3(4f, 0.9f, 1.4f); }
            else if (roll < 0.55f) { kind = PropKind.Wall; size = new Vector3(3.2f, 1.05f, 0.45f); colour = (byte)_rng.Range(0, 3); }
            else if (roll < 0.8f) { kind = PropKind.Crate; size = CrateStack; colour = 2; }
            else { kind = PropKind.Dumpster; size = new Vector3(2f, 1.4f, 1.1f); colour = (byte)_rng.Range(0, 3); }
            if (!alongX) size = new Vector3(size.z, size.y, size.x);
            AddPropAt(kind, x, z, size, SolidFlags.Solid, 0f, colour);
            // A stack gets a single crate beside it, a step to climb by
            if (kind == PropKind.Crate)
                AddPropAt(PropKind.Crate, x + (alongX ? 1.15f : 0f), z + (alongX ? 0f : 1.15f), new Vector3(1.1f, 1.1f, 1.1f), SolidFlags.Solid, 0f, 1);
        }

        // ------------------------------------------------------------------ streets

        /// <summary>A monument on every junction, newsstands on block corners, then cover, trucks, shelters and loot along every street segment.</summary>
        private void ShooterStreets()
        {
            int k = 0;
            for (int j = 0; j <= Blocks; j++)
            for (int i = 0; i <= Blocks; i++)
            {
                _rng = StreetRandom(k++);
                Junction(i, j);
                if (i < Blocks && j < Blocks) Corners(i, j);
            }
            for (int s = 0; s <= Blocks; s++)
            for (int b = 0; b < Blocks; b++)
            for (int axis = 0; axis < 2; axis++)
            {
                _rng = StreetRandom(k++);
                ShooterSegment(s, b, axis == 0);
            }
        }

        /// <summary>
        /// A traffic island in the middle of a junction with a statue on a plinth: it breaks the sightline down the
        /// middle of both streets, and the statue's colour tells the junctions apart (a landmark). Cars go round it.
        /// </summary>
        private void Junction(int i, int j)
        {
            float x = StreetCenter(i), z = StreetCenter(j);
            AddPropAt(PropKind.Steps, x, z, new Vector3(7.5f, 0.35f, 7.5f), SolidFlags.Walkable | SolidFlags.Shots);
            AddPropAt(PropKind.Statue, x, z, new Vector3(4.6f, 5f, 4.6f), SolidFlags.Move | SolidFlags.Shots | SolidFlags.Sight | SolidFlags.Walkable, 0f, (byte)((i + j * 2) % 4));
        }

        /// <summary>
        /// A newsstand on most block corners, across the sidewalk: it ends the sightline along both sidewalks there
        /// and is a low roof to climb (2.6 m, a wall climb).
        /// </summary>
        private void Corners(int i, int j)
        {
            float x0 = BlockMin(i), z0 = BlockMin(j), s = BlockSize;
            Vector3 size = new Vector3(2.4f, 2.6f, 2.4f);
            for (int k = 0; k < 4; k++)
            {
                if (!_rng.Chance(0.7f)) continue;
                float x = (k & 1) == 0 ? x0 + 1.3f : x0 + s - 1.3f, z = (k & 2) == 0 ? z0 + 1.3f : z0 + s - 1.3f;
                Vector2 lo = new Vector2(x - 1.5f, z - 1.5f), hi = new Vector2(x + 1.5f, z + 1.5f);
                if (Overlaps(lo, hi)) continue;
                AddPropAt(PropKind.Kiosk, x, z, size, SolidFlags.Solid, 0f, (byte)_rng.Range(0, 6));
            }
        }

        /// <summary>
        /// One street between two junctions: two lane blockers past its middle on opposite sides, a truck and a second
        /// truck or roadworks (a skip and a barrier), so every lane's sightline ends within a block; kerb cover every
        /// <see cref="CannonSettings.coverSpacing"/> metres with the sides taking turns; bus shelters at the kerb (soft
        /// cover); now and then a loot spot. The first 30 m stay clear of blockers (the training's run, MatchSim.TrainingSpot).
        /// </summary>
        private void ShooterSegment(int s, int b, bool alongZ)
        {
            CannonSettings cfg = CannonSettings.Current;
            float street = StreetCenter(s), a0 = BlockMin(b), a1 = a0 + BlockSize;
            float sideA = ((s + b + (alongZ ? 1 : 0)) & 1) == 0 ? 1f : -1f;
            float atA = a0 + 33f + _rng.Range(0f, 4f), atB = a0 + 54f + _rng.Range(0f, 4f);
            // The lane blockers reach from the monuments' edge (2.3 m out) to the parked cars' (5.25 m), so no lane
            // runs past both
            Vector3 truck = new Vector3(3f, 2.9f, 8.5f);
            StreetProp(PropKind.Car, street, atA, sideA * 3.75f, truck, alongZ, SolidFlags.Solid, (byte)_rng.Range(0, 8));
            // The second blocker: another truck, roadworks (a skip and a barrier), or a police checkpoint (session 19: a
            // sandbag wall, a police car and a barrier, the GDD's checkpoint)
            float lane = _rng.Value;
            if (lane < 0.45f) StreetProp(PropKind.Car, street, atB, -sideA * 3.75f, truck, alongZ, SolidFlags.Solid, (byte)_rng.Range(0, 8));
            else if (lane < 0.75f)
            {
                StreetProp(PropKind.Container, street, atB, -sideA * 3.75f, new Vector3(3f, 2.6f, 6f), alongZ, SolidFlags.Solid, (byte)_rng.Range(0, 6));
                StreetProp(PropKind.Barrier, street, atB - 4.5f, -sideA * 3.75f, new Vector3(3f, 1f, 0.6f), alongZ, SolidFlags.Solid);
            }
            else
            {
                StreetProp(PropKind.Sandbags, street, atB - 3.4f, -sideA * 3.75f, new Vector3(3f, 1.1f, 0.8f), alongZ, SolidFlags.Solid);
                StreetProp(PropKind.Car, street, atB + 0.6f, -sideA * 3.75f, new Vector3(2.1f, 1.5f, 4.4f), alongZ, SolidFlags.Solid, PoliceColour);
                StreetProp(PropKind.Barrier, street, atB + 4.4f, -sideA * 3.75f, new Vector3(3f, 1f, 0.6f), alongZ, SolidFlags.Solid);
            }

            float side = _rng.Chance(0.5f) ? 1f : -1f;
            Vector2 spacing = cfg.coverSpacing;
            for (float a = a0 + _rng.Range(3f, 6f); a < a1 - 3f; a += _rng.Range(spacing.x, spacing.y), side = -side)
            {
                if ((side == sideA && Mathf.Abs(a - atA) < 6.5f) || (side == -sideA && Mathf.Abs(a - atB) < 7f)) continue;
                float roll = _rng.Value;
                if (roll < 0.45f) StreetProp(PropKind.Car, street, a, side * 6.3f, new Vector3(2.1f, 1.5f, 4.4f), alongZ, SolidFlags.Solid, (byte)_rng.Range(0, 8));
                else if (roll < 0.57f) StreetProp(PropKind.Planter, street, a, side * 7.4f, new Vector3(1.4f, 0.9f, 4f), alongZ, SolidFlags.Solid);
                else if (roll < 0.7f) StreetProp(PropKind.Barrier, street, a, side * 7.2f, new Vector3(0.6f, 1f, 3f), alongZ, SolidFlags.Solid);
                // A hot dog cart at the kerb: taller than an eye, so it ends the kerb lane's sightline
                else if (roll < 0.85f) StreetProp(PropKind.Stall, street, a, side * 8.4f, new Vector3(2.2f, 2.3f, 3.2f), alongZ, SolidFlags.Solid, (byte)_rng.Range(0, 6));
                else if (roll < 0.93f) StreetProp(PropKind.Dumpster, street, a, side * 8.3f, new Vector3(1.1f, 1.4f, 2f), alongZ, SolidFlags.Solid, (byte)_rng.Range(0, 3));
                else
                {
                    StreetProp(PropKind.Crate, street, a - 0.6f, side * 8.2f, CrateStack, alongZ, SolidFlags.Solid, 2);
                    StreetProp(PropKind.Crate, street, a + 0.6f, side * 8.2f, new Vector3(1.1f, 1.1f, 1.1f), alongZ, SolidFlags.Solid, 1);
                }
            }

            // Bus shelters at the kerb (soft cover, GDD: they hide you and stop no bullets), clear of the corners
            for (int k = 0; k < 2; k++)
            {
                float sh = k == 0 ? 1f : -1f, at = _rng.Range(a0 + 10f, a1 - 10f);
                if (!_rng.Chance(0.45f)) continue;
                Vector3 size = new Vector3(1.3f, 2.6f, 3.6f);
                if (Mathf.Abs(street + sh * 9.6f) < Half - 2f && Free(street, at, sh * 9.6f, size, alongZ))
                    StreetProp(PropKind.Shelter, street, at, sh * 9.6f, size, alongZ, SolidFlags.Move | SolidFlags.Sight | SolidFlags.Walkable, (byte)_rng.Range(0, 6));
            }

            if (_rng.Chance(0.45f))
            {
                float a = _rng.Range(a0 + 4f, a1 - 4f), off = _rng.Range(-5f, 5f);
                if (alongZ) AddSpot(street + off, a, 0);
                else AddSpot(a, street + off, 0);
            }
        }

        /// <summary>A prop in a street, <paramref name="off"/> from its middle; size is across, height, along the street.</summary>
        private void StreetProp(PropKind kind, float street, float a, float off, Vector3 size, bool alongZ, SolidFlags flags, byte colour = 0)
        {
            // Keep a step's room from the edge walls along the outer streets
            float limit = Half - 1f - size.x * 0.5f;
            off = Mathf.Clamp(street + off, -limit, limit) - street;
            if (alongZ) AddPropAt(kind, street + off, a, new Vector3(size.x, size.y, size.z), flags, 0f, colour);
            else AddPropAt(kind, a, street + off, new Vector3(size.z, size.y, size.x), flags, 0f, colour);
        }

        /// <summary>True when nothing built so far overlaps a street prop's box (with a margin).</summary>
        private bool Free(float street, float a, float off, Vector3 size, bool alongZ)
        {
            Vector2 c = alongZ ? new Vector2(street + off, a) : new Vector2(a, street + off);
            Vector2 h = alongZ ? new Vector2(size.x, size.z) * 0.5f : new Vector2(size.z, size.x) * 0.5f;
            return !Overlaps(c - h - Vector2.one * 0.3f, c + h + Vector2.one * 0.3f);
        }

        /// <summary>True when a building or prop placed so far overlaps the rectangle (flat).</summary>
        private bool Overlaps(Vector2 lo, Vector2 hi)
        {
            foreach (Building b in buildings)
                if (lo.x < b.max.x && hi.x > b.min.x && lo.y < b.max.z && hi.y > b.min.z) return true;
            foreach (Prop p in props)
                if (lo.x < p.max.x && hi.x > p.min.x && lo.y < p.max.z && hi.y > p.min.z) return true;
            return false;
        }

        // ------------------------------------------------------------------ loot spots

        /// <summary>
        /// Moves every street-level loot spot that ended up in or on a prop to the nearest open ground within 4 m, or
        /// drops it (the new cover is dense enough to land on a few). Needs the collision built.
        /// </summary>
        private void ClearSpots()
        {
            float step = CannonSettings.Current.stepHeight;
            for (int k = lootSpots.Count - 1; k >= 0; k--)
            {
                LootSpot s = lootSpots[k];
                if (s.position.y > 0.1f || SpotOpen(s.position, step)) continue;
                bool moved = false;
                for (float d = 0.5f; d <= 4f && !moved; d += 0.5f)
                for (int a = 0; a < 8 && !moved; a++)
                {
                    float ang = a * Mathf.PI * 0.25f;
                    Vector3 p = s.position + new Vector3(Mathf.Cos(ang) * d, 0f, Mathf.Sin(ang) * d);
                    if (!SpotOpen(p, step)) continue;
                    s.position = p;
                    lootSpots[k] = s;
                    moved = true;
                }
                if (!moved) lootSpots.RemoveAt(k);
            }
        }

        private bool SpotOpen(Vector3 p, float step) =>
            Mathf.Abs(p.x) < Half - 2f && Mathf.Abs(p.z) < Half - 2f &&
            collision.GroundHeight(p.x, p.z, 0.7f, 3f) < 0.3f && !collision.Blocked(p, 0.7f, 1.7f, step);
    }
}
