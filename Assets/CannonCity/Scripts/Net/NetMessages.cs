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
        Events = 5
    }

    /// <summary>Bits of <see cref="SnapFighter.flags"/>: what the view needs to animate a fighter.</summary>
    [System.Flags]
    public enum SnapFlags : byte
    {
        None = 0,
        Crouched = 1,
        Sprinting = 2,
        Grounded = 4,
        Flung = 8,
        Reloading = 16,
        Healing = 32,
        Protected = 64,
        Aiming = 128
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

        public bool Has(SnapFlags f) => (flags & f) != 0;
    }

    /// <summary>What only the player whose fighter it is gets: inventory, prediction data, own stats.</summary>
    public struct PrivateState
    {
        public Vector3 velocity;
        public MotionFlags motionFlags;
        public int activeSlot;
        public GunSlot gun0, gun1, gun2;
        public int ammoLight, ammoHeavy, ammoShells;
        public int grenades, bandages, medkits;
        public float reload01, heal01;
        public int healKind;
        public int knockouts, damage, placement;
        public bool stunned;
        public NetId knockedOutBy;
        public Vector3 flightTarget;

        public GunSlot Gun(int i) => i == 0 ? gun0 : i == 1 ? gun1 : gun2;

        public int Ammo(AmmoKind k) => k == AmmoKind.Light ? ammoLight : k == AmmoKind.Heavy ? ammoHeavy : k == AmmoKind.Shells ? ammoShells : 0;
    }

    public struct SnapProjectile
    {
        public uint id;
        public ProjectileKind kind;
        public Vector3 position;
    }

    public static class NetProtocol
    {
        public const byte Version = 1;
        /// <summary>Inputs per input message: the newest and the ones before it, against packet loss (GDD: 3).</summary>
        public const int InputRedundancy = 3;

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
            w.Byte((byte)f.flags);
            w.Pos(f.position);
            w.Angle(f.yaw);
            w.Byte(f.health);
            w.Byte(f.armour);
            w.Byte((byte)f.gun);
        }

        public static SnapFighter ReadFighter(ref NetReader r) => new SnapFighter
        {
            index = r.Byte(),
            mode = (FighterMode)r.Byte(),
            flags = (SnapFlags)r.Byte(),
            position = r.Pos(),
            yaw = r.Angle(),
            health = r.Byte(),
            armour = r.Byte(),
            gun = (GunKind)r.Byte()
        };

        public static void Write(NetWriter w, in PrivateState p)
        {
            w.Short(CmS(p.velocity.x));
            w.Short(CmS(p.velocity.y));
            w.Short(CmS(p.velocity.z));
            w.Byte((byte)p.motionFlags);
            w.Byte((byte)p.activeSlot);
            WriteSlot(w, p.gun0);
            WriteSlot(w, p.gun1);
            WriteSlot(w, p.gun2);
            w.VarUInt((uint)Mathf.Max(0, p.ammoLight));
            w.VarUInt((uint)Mathf.Max(0, p.ammoHeavy));
            w.VarUInt((uint)Mathf.Max(0, p.ammoShells));
            w.Byte((byte)Mathf.Clamp(p.grenades, 0, 255));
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
                motionFlags = (MotionFlags)r.Byte(),
                activeSlot = r.Byte(),
                gun0 = ReadSlot(ref r),
                gun1 = ReadSlot(ref r),
                gun2 = ReadSlot(ref r),
                ammoLight = (int)r.VarUInt(),
                ammoHeavy = (int)r.VarUInt(),
                ammoShells = (int)r.VarUInt(),
                grenades = r.Byte(),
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

        private static short CmS(float v) => (short)Mathf.Clamp(Mathf.RoundToInt(v * 100f), short.MinValue, short.MaxValue);
    }
}
