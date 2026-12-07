using UnityEngine;

namespace CannonCity
{
    /// <summary>The net session's messages (GDD: join, input, snapshot and event messages). First byte of every packet.</summary>
    public enum NetMsg : byte
    {
        /// <summary>Client to host, reliable: version, player id, name.</summary>
        Hello = 1,
        /// <summary>Host to client, reliable: a match starts (seed, your fighter, the roster).</summary>
        Welcome = 2,
        /// <summary>Client to host, unreliable: the newest input and the two before it.</summary>
        Input = 3,
        /// <summary>Host to client, unreliable: the state of the match for this player.</summary>
        Snapshot = 4,
        /// <summary>Host to client, reliable: what happened in a tick.</summary>
        Events = 5,
        /// <summary>Client to host, reliable: what the player's camera shows round their fighter (fair sight), when it changes.</summary>
        View = 6
    }

    /// <summary>Bits of <see cref="SnapFighter.flags"/>: what the view needs to animate a fighter.</summary>
    [System.Flags]
    public enum SnapFlags : uint
    {
        None = 0,
        Crouched = 1,
        Sprinting = 2,
        Grounded = 4,
        Flung = 8,
        Reloading = 16,
        Healing = 32,
        Protected = 64,
        Aiming = 128,
        WallRun = 256,
        WallClimb = 512,
        Hanging = 1024,
        Climbing = 2048,
        /// <summary>On a wall run, the wall is on the fighter's left (they lean right).</summary>
        WallLeft = 4096,
        /// <summary>On a roof ladder (with <see cref="Climbing"/>: getting onto it from the roof).</summary>
        Ladder = 8192,
        /// <summary>Down after a blast, getting up (no control).</summary>
        Down = 16384,
        /// <summary>Dancing an emote: <see cref="SnapFighter.emote"/> follows.</summary>
        Emote = 32768,
        /// <summary>Riding the skateboard (session 19).</summary>
        Board = 65536
    }

    /// <summary>One fighter as every player sees it.</summary>
    public struct SnapFighter
    {
        public byte index;
        public FighterMode mode;
        public SnapFlags flags;
        public Vector3 position;
        public float yaw;
        public byte health, armour;
        public GunKind gun;
        /// <summary>Knockouts scored and times knocked out (the brawl's scoreboard).</summary>
        public byte kills, deaths;
        /// <summary>The cannon the fighter sits in (fighters choose one on the deck), or the one kept for them.</summary>
        public byte cannon;
        /// <summary>In the cannon, where it is aimed; in flight, where it comes down (x, z; zero otherwise): the other fighters' dots on the cannon view (GDD).</summary>
        public Vector2 aim;
        /// <summary>The emote being danced (1..3), sent only with <see cref="SnapFlags.Emote"/>.</summary>
        public byte emote;

        public bool Has(SnapFlags f) => (flags & f) != 0;
        public bool HasAim => mode == FighterMode.Cannon || mode == FighterMode.Flying;
    }

    /// <summary>What only the player whose fighter it is gets: inventory, prediction data, own stats.</summary>
    public struct PrivateState
    {
        public Vector3 velocity;
        public MotionFlags motionFlags;
        /// <summary>The parkour part of <see cref="FighterMotion"/>, so prediction replays a hang or a wall run exactly.</summary>
        public byte wall;
        public float parkourTimer, ledge, cooldown;
        public int activeSlot;
        public GunSlot gun0, gun1, gun2;
        public int ammoLight, ammoHeavy, ammoShells, ammoExplosive;
        public ThrowableKind throwableKind;
        public int throwables, bandages, medkits;
        public float reload01, heal01;
        public int healKind;
        public int knockouts, damage, placement;
        public bool stunned;
        public NetId knockedOutBy;
        public Vector3 flightTarget;

        public GunSlot Gun(int i) => i == 0 ? gun0 : i == 1 ? gun1 : gun2;

        public int Ammo(AmmoKind k) => k == AmmoKind.Light ? ammoLight : k == AmmoKind.Heavy ? ammoHeavy : k == AmmoKind.Shells ? ammoShells : k == AmmoKind.Explosive ? ammoExplosive : 0;
    }

    public struct SnapProjectile
    {
        public uint id;
        public ProjectileKind kind;
        public Vector3 position;
    }

    public static class NetProtocol
    {
        /// <summary>
        /// 7: fighters in a cannon or in flight carry their aim (the landing dots on the cannon view); roof ladders (MotionFlags.Ladder, SnapFlags.Ladder).
        /// 8: emotes (InputButtons.Emote, SnapFlags.Emote and a byte), down after a blast (SnapFlags.Down), onto a ladder from its roof (MotionFlags.LadderTop).
        /// 9: M3 guns and throwables (new GunKind and ItemType values, ProjectileKind Smoke and Sticky, the Smoke event), explosive ammo and the throwable's kind in the private state.
        /// 10: the skateboard (InputButtons.Board, MotionFlags.Board and BoardHeld, SnapFlags.Board: the snapshot's flags are a varint now) and breakable cars (the Car event).
        /// 11: the bazooka, the bounce bomb, fire bomb and flash (new GunKind, ThrowableKind, ItemType and ProjectileKind values), the Fire, Flash and Broke events (breakable crates and barriers).
        /// </summary>
        public const byte Version = 11;
        /// <summary>Inputs per input message: the newest and the ones before it, against packet loss (GDD: 3).</summary>
        public const int InputRedundancy = 3;

        /// <summary>A screen outline round the fighter: corner count, then each corner's x and z in centimetres from the feet.</summary>
        public static void WriteView(NetWriter w, Vector2[] corners)
        {
            int n = Mathf.Min(corners.Length, 8);
            w.Byte((byte)n);
            for (int i = 0; i < n; i++)
            {
                w.Short((short)Mathf.Clamp(Mathf.RoundToInt(corners[i].x * 100f), short.MinValue, short.MaxValue));
                w.Short((short)Mathf.Clamp(Mathf.RoundToInt(corners[i].y * 100f), short.MinValue, short.MaxValue));
            }
        }

        public static Vector2[] ReadView(ref NetReader r)
        {
            int n = Mathf.Min(r.Byte(), 8);
            Vector2[] corners = new Vector2[n];
            for (int i = 0; i < n; i++) corners[i] = new Vector2(r.Short() * 0.01f, r.Short() * 0.01f);
            return corners;
        }

        public static void Write(NetWriter w, in FighterInput i)
        {
            w.UInt(i.seq);
            w.SByte(i.moveX);
            w.SByte(i.moveZ);
            w.UShort(i.aimYaw);
            w.UShort((ushort)i.buttons);
            w.Byte(i.slot);
            w.Short(i.targetX);
            w.Short(i.targetZ);
            w.UShort(i.viewTick);
        }

        public static FighterInput ReadInput(ref NetReader r)
        {
            FighterInput i = new FighterInput
            {
                seq = r.UInt(),
                moveX = r.SByte(),
                moveZ = r.SByte(),
                aimYaw = r.UShort(),
                buttons = (InputButtons)r.UShort(),
                slot = r.Byte(),
                targetX = r.Short(),
                targetZ = r.Short(),
                viewTick = r.UShort()
            };
            return i;
        }

        /// <summary>An event with a presence mask, so a pickup removal costs a few bytes and a shot about fifteen.</summary>
        public static void Write(NetWriter w, in SimEvent e)
        {
            byte mask = 0;
            if (e.a.IsValid) mask |= 1;
            if (e.b.IsValid) mask |= 2;
            if (e.pos != Vector3.zero) mask |= 4;
            if (e.pos2 != Vector3.zero) mask |= 8;
            if (e.value != 0) mask |= 16;
            if (e.item != 0) mask |= 32;
            if (e.flags != 0) mask |= 64;
            w.Byte((byte)e.kind);
            w.Byte(mask);
            if ((mask & 1) != 0) w.VarUInt(e.a.Value);
            if ((mask & 2) != 0) w.VarUInt(e.b.Value);
            if ((mask & 4) != 0) w.Pos(e.pos);
            if ((mask & 8) != 0) w.Pos(e.pos2);
            if ((mask & 16) != 0) w.VarInt(e.value);
            if ((mask & 32) != 0) w.Byte(e.item);
            if ((mask & 64) != 0) w.Byte(e.flags);
        }

        public static SimEvent ReadEvent(ref NetReader r)
        {
            SimEvent e = new SimEvent { kind = (SimEventKind)r.Byte() };
            byte mask = r.Byte();
            if ((mask & 1) != 0) e.a = new NetId(r.VarUInt());
            if ((mask & 2) != 0) e.b = new NetId(r.VarUInt());
            if ((mask & 4) != 0) e.pos = r.Pos();
            if ((mask & 8) != 0) e.pos2 = r.Pos();
            if ((mask & 16) != 0) e.value = r.VarInt();
            if ((mask & 32) != 0) e.item = r.Byte();
            if ((mask & 64) != 0) e.flags = r.Byte();
            return e;
        }

        public static void Write(NetWriter w, in SnapFighter f)
        {
            w.Byte(f.index);
            w.Byte((byte)f.mode);
            // A varint: one or two bytes for the usual flags, three with the rarer high bits (session 19)
            w.VarUInt((uint)f.flags);
            w.Pos(f.position);
            w.Angle(f.yaw);
            w.Byte(f.health);
            w.Byte(f.armour);
            w.Byte((byte)f.gun);
            w.Byte(f.kills);
            w.Byte(f.deaths);
            w.Byte(f.cannon);
            if (f.Has(SnapFlags.Emote)) w.Byte(f.emote);
            if (!f.HasAim) return;
            // Decimetres: the map is 470 m across
            w.Short(Dm(f.aim.x));
            w.Short(Dm(f.aim.y));
        }

        public static SnapFighter ReadFighter(ref NetReader r)
        {
            SnapFighter f = new SnapFighter
            {
                index = r.Byte(),
                mode = (FighterMode)r.Byte(),
                flags = (SnapFlags)r.VarUInt(),
                position = r.Pos(),
                yaw = r.Angle(),
                health = r.Byte(),
                armour = r.Byte(),
                gun = (GunKind)r.Byte(),
                kills = r.Byte(),
                deaths = r.Byte(),
                cannon = r.Byte()
            };
            if (f.Has(SnapFlags.Emote)) f.emote = r.Byte();
            if (f.HasAim) f.aim = new Vector2(r.Short() * 0.1f, r.Short() * 0.1f);
            return f;
        }

        public static void Write(NetWriter w, in PrivateState p)
        {
            w.Short(CmS(p.velocity.x));
            w.Short(CmS(p.velocity.y));
            w.Short(CmS(p.velocity.z));
            w.UShort((ushort)p.motionFlags);
            w.Byte(p.wall);
            w.UShort(Ms(p.parkourTimer));
            w.Short(CmS(p.ledge));
            w.UShort(Ms(p.cooldown));
            w.Byte((byte)p.activeSlot);
            WriteSlot(w, p.gun0);
            WriteSlot(w, p.gun1);
            WriteSlot(w, p.gun2);
            w.VarUInt((uint)Mathf.Max(0, p.ammoLight));
            w.VarUInt((uint)Mathf.Max(0, p.ammoHeavy));
            w.VarUInt((uint)Mathf.Max(0, p.ammoShells));
            w.VarUInt((uint)Mathf.Max(0, p.ammoExplosive));
            w.Byte((byte)p.throwableKind);
            w.Byte((byte)Mathf.Clamp(p.throwables, 0, 255));
            w.Byte((byte)Mathf.Clamp(p.bandages, 0, 255));
            w.Byte((byte)Mathf.Clamp(p.medkits, 0, 255));
            w.Unit(p.reload01);
            w.Unit(p.heal01);
            w.Byte((byte)p.healKind);
            w.VarUInt((uint)Mathf.Max(0, p.knockouts));
            w.VarUInt((uint)Mathf.Max(0, p.damage));
            w.Byte((byte)Mathf.Clamp(p.placement, 0, 255));
            w.Bool(p.stunned);
            w.VarUInt(p.knockedOutBy.Value);
            w.Pos(p.flightTarget);
        }

        public static PrivateState ReadPrivate(ref NetReader r)
        {
            PrivateState p = new PrivateState
            {
                velocity = new Vector3(r.Short() * 0.01f, r.Short() * 0.01f, r.Short() * 0.01f),
                motionFlags = (MotionFlags)r.UShort(),
                wall = r.Byte(),
                parkourTimer = r.UShort() * 0.001f,
                ledge = r.Short() * 0.01f,
                cooldown = r.UShort() * 0.001f,
                activeSlot = r.Byte(),
                gun0 = ReadSlot(ref r),
                gun1 = ReadSlot(ref r),
                gun2 = ReadSlot(ref r),
                ammoLight = (int)r.VarUInt(),
                ammoHeavy = (int)r.VarUInt(),
                ammoShells = (int)r.VarUInt(),
                ammoExplosive = (int)r.VarUInt(),
                throwableKind = (ThrowableKind)r.Byte(),
                throwables = r.Byte(),
                bandages = r.Byte(),
                medkits = r.Byte(),
                reload01 = r.Unit(),
                heal01 = r.Unit(),
                healKind = r.Byte(),
                knockouts = (int)r.VarUInt(),
                damage = (int)r.VarUInt(),
                placement = r.Byte(),
                stunned = r.Bool(),
                knockedOutBy = new NetId(r.VarUInt()),
                flightTarget = r.Pos()
            };
            return p;
        }

        private static void WriteSlot(NetWriter w, GunSlot s)
        {
            w.Byte((byte)s.kind);
            w.Byte((byte)Mathf.Clamp(s.mag, 0, 255));
        }

        private static GunSlot ReadSlot(ref NetReader r) => new GunSlot { kind = (GunKind)r.Byte(), mag = r.Byte() };

        private static ushort Ms(float seconds) => (ushort)Mathf.Clamp(Mathf.RoundToInt(seconds * 1000f), 0, ushort.MaxValue);

        private static short CmS(float v) => (short)Mathf.Clamp(Mathf.RoundToInt(v * 100f), short.MinValue, short.MaxValue);

        private static short Dm(float v) => (short)Mathf.Clamp(Mathf.RoundToInt(v * 10f), short.MinValue, short.MaxValue);
    }
}
