using System;
using UnityEngine;

namespace CannonCity
{
    public enum MatchPhase : byte
    {
        /// <summary>On the cannon deck: fists only, no damage.</summary>
        Lobby,
        /// <summary>The launch window: fighters aim and fire their cannons; whoever has landed already plays.</summary>
        Launch,
        Play,
        /// <summary>One fighter left (or none): the victory pose, then results.</summary>
        Ended
    }

    public enum FighterMode : byte
    {
        /// <summary>Walking about the pier before the launch.</summary>
        Deck,
        /// <summary>In a cannon, aiming.</summary>
        Cannon,
        Flying,
        Ground,
        /// <summary>Knocked out: a ragdoll, then gone.</summary>
        Out
    }

    [Flags]
    public enum InputButtons : ushort
    {
        None = 0,
        Fire = 1 << 0,
        /// <summary>Aim down sights (the view leans forward, spread tightens).</summary>
        Aim = 1 << 1,
        Sprint = 1 << 2,
        Crouch = 1 << 3,
        Jump = 1 << 4,
        Reload = 1 << 5,
        /// <summary>Pick up the nearest thing (guns need it unless a slot is empty).</summary>
        Use = 1 << 6,
        /// <summary>Throw a grenade at the target point (the client sends it for one tick, on release).</summary>
        Throw = 1 << 7,
        Heal = 1 << 8,
        /// <summary>In flight: land sooner and steeper.</summary>
        Dive = 1 << 9,
        /// <summary>Two bits for an emote (1..3, <see cref="FighterInput.Emote"/>), sent for one tick like Throw.</summary>
        EmoteLow = 1 << 10,
        EmoteHigh = 1 << 11,
        Emote = EmoteLow | EmoteHigh,
        /// <summary>Gets on or off the skateboard (session 19), sent for one tick like Throw; the motor takes a fresh press only.</summary>
        Board = 1 << 12
    }

    /// <summary>
    /// One tick of a fighter's controls (GDD rule: all play goes through input commands, players and bots alike).
    /// Small and plain so it can be sent at 30 Hz with the last three repeated against packet loss.
    /// </summary>
    public struct FighterInput
    {
        /// <summary>The sender's input number; the authority acks the last one it ran, for prediction.</summary>
        public uint seq;
        /// <summary>Move stick in -127..127 (x east, z north: the camera's heading is fixed to the street grid).</summary>
        public sbyte moveX, moveZ;
        /// <summary>Aim heading, 0..65535 for 0..360 degrees, 0 north (+z), clockwise seen from above.</summary>
        public ushort aimYaw;
        public InputButtons buttons;
        /// <summary>The gun slot the player wants in hand (0..2).</summary>
        public byte slot;
        /// <summary>Cannon aim and throw landing point, in decimetres.</summary>
        public short targetX, targetZ;
        /// <summary>Low 16 bits of the authority tick this player saw the others at (lag compensation).</summary>
        public ushort viewTick;

        public Vector2 Move => new Vector2(moveX / 127f, moveZ / 127f);
        public float Yaw => aimYaw * (360f / 65536f);
        public Vector3 AimDirection => YawToDirection(Yaw);
        public Vector3 Target => new Vector3(targetX * 0.1f, 0f, targetZ * 0.1f);
        public bool Has(InputButtons b) => (buttons & b) != 0;
        /// <summary>The emote asked for this tick (1..3; 0 none).</summary>
        public int Emote => ((int)buttons >> 10) & 3;

        public void SetEmote(int n) => buttons = (buttons & ~InputButtons.Emote) | (InputButtons)((Mathf.Clamp(n, 0, 3) & 3) << 10);

        public void SetMove(Vector2 move)
        {
            if (move.sqrMagnitude > 1f) move.Normalize();
            moveX = (sbyte)Mathf.Clamp(Mathf.RoundToInt(move.x * 127f), -127, 127);
            moveZ = (sbyte)Mathf.Clamp(Mathf.RoundToInt(move.y * 127f), -127, 127);
        }

        public void SetYaw(float degrees) => aimYaw = (ushort)(Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) * (65536f / 360f)) & 0xFFFF);

        public void SetTarget(Vector3 p)
        {
            targetX = (short)Mathf.Clamp(Mathf.RoundToInt(p.x * 10f), short.MinValue, short.MaxValue);
            targetZ = (short)Mathf.Clamp(Mathf.RoundToInt(p.z * 10f), short.MinValue, short.MaxValue);
        }

        public static Vector3 YawToDirection(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
        }

        public static float DirectionToYaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    [Flags]
    public enum MotionFlags : ushort
    {
        None = 0,
        Grounded = 1,
        Crouched = 2,
        /// <summary>Jump was held last tick (a jump needs a fresh press).</summary>
        JumpHeld = 4,
        /// <summary>Thrown by a blast: no control until landing.</summary>
        Flung = 8,
        Sprinting = 16,
        /// <summary>Running along a wall beside them (<see cref="FighterMotion.wall"/>).</summary>
        WallRun = 32,
        /// <summary>Running up the wall in front of them.</summary>
        WallClimb = 64,
        /// <summary>Hanging from a ledge by the hands.</summary>
        Hanging = 128,
        /// <summary>Pulling up from a hang onto the ledge.</summary>
        Climbing = 256,
        /// <summary>A wall run or wall climb was used since the feet last touched the ground.</summary>
        ParkourUsed = 512,
        /// <summary>On a roof ladder (<see cref="FighterMotion.wall"/> its wall, <see cref="FighterMotion.ledge"/> the roof).</summary>
        Ladder = 1024,
        /// <summary>Getting onto a roof ladder from its roof: turned to the wall, stepping back over the edge onto the rungs.</summary>
        LadderTop = 2048,
        /// <summary>Riding the skateboard (session 19): the motor carves and glides instead of running (FighterMotor.StepBoard).</summary>
        Board = 4096,
        /// <summary>The board button was held last tick (getting on or off needs a fresh press).</summary>
        BoardHeld = 8192,
        /// <summary>Any parkour state where the motor, not the stick, moves the fighter.</summary>
        OnWall = WallRun | WallClimb | Hanging | Climbing | Ladder | LadderTop
    }

    /// <summary>The part of a fighter that moves: what the client predicts for its own fighter (FighterMotor).</summary>
    public struct FighterMotion
    {
        /// <summary>Feet position.</summary>
        public Vector3 position;
        public Vector3 velocity;
        public MotionFlags flags;
        /// <summary>The wall a parkour state is on: 0 none, 1 +x, 2 -x, 3 +z, 4 -z (the direction from the fighter into it).</summary>
        public byte wall;
        /// <summary>Seconds in the current parkour state (wall run, wall climb, hang, climb).</summary>
        public float timer;
        /// <summary>Height of the ledge top while hanging or climbing.</summary>
        public float ledge;
        /// <summary>Seconds before a ledge can be grabbed again (after letting go).</summary>
        public float cooldown;

        public bool Has(MotionFlags f) => (flags & f) != 0;

        /// <summary>The direction into <see cref="wall"/> (zero when there is none).</summary>
        public Vector3 WallDirection => WallDir(wall);

        public static Vector3 WallDir(byte w)
        {
            switch (w)
            {
                case 1: return Vector3.right;
                case 2: return Vector3.left;
                case 3: return Vector3.forward;
                case 4: return Vector3.back;
                default: return Vector3.zero;
            }
        }

        public void Set(MotionFlags f, bool on)
        {
            if (on) flags |= f;
            else flags &= ~f;
        }
    }

    public struct GunSlot
    {
        public GunKind kind;
        /// <summary>Rounds in the magazine.</summary>
        public int mag;
    }

    /// <summary>Everything that can lie on the ground. Sent as a byte.</summary>
    public enum ItemType : byte
    {
        None,
        Revolver, Uzi, Shotgun, AK47,
        AmmoLight, AmmoHeavy, AmmoShells,
        Grenade, Bandage, Medkit,
        VestLight, VestMedium,
        // M3 (session 18), appended so the values above keep their bytes
        Tech9, DesertEagle, DoubleBarrel, M16, Dragunov, Minigun, M79,
        AmmoExplosive,
        Smoke, Sticky,
        // Session 19
        Bazooka, Impulse, FireBomb, Flash
    }

    public static class Items
    {
        // Guns sit in two runs: M1's four, and M3's seven after the vests (GunKind keeps one run: AK47 then Tech9)
        public static bool IsGun(ItemType t) => (t >= ItemType.Revolver && t <= ItemType.AK47) || (t >= ItemType.Tech9 && t <= ItemType.M79) || t == ItemType.Bazooka;

        public static GunKind Gun(ItemType t) =>
            t >= ItemType.Revolver && t <= ItemType.AK47 ? (GunKind)(t - ItemType.Revolver + GunKind.Revolver)
            : t >= ItemType.Tech9 && t <= ItemType.M79 ? (GunKind)(t - ItemType.Tech9 + GunKind.Tech9)
            : t == ItemType.Bazooka ? GunKind.Bazooka
            : GunKind.None;

        public static ItemType FromGun(GunKind g) =>
            g >= GunKind.Revolver && g <= GunKind.AK47 ? (ItemType)((int)ItemType.Revolver + (g - GunKind.Revolver))
            : g >= GunKind.Tech9 && g <= GunKind.M79 ? (ItemType)((int)ItemType.Tech9 + (g - GunKind.Tech9))
            : g == GunKind.Bazooka ? ItemType.Bazooka
            : ItemType.None;

        public static ItemType AmmoItem(AmmoKind a) =>
            a == AmmoKind.Light ? ItemType.AmmoLight : a == AmmoKind.Heavy ? ItemType.AmmoHeavy : a == AmmoKind.Shells ? ItemType.AmmoShells
            : a == AmmoKind.Explosive ? ItemType.AmmoExplosive : ItemType.None;

        public static bool IsThrowable(ItemType t) =>
            t == ItemType.Grenade || t == ItemType.Smoke || t == ItemType.Sticky || t == ItemType.Impulse || t == ItemType.FireBomb || t == ItemType.Flash;

        public static ThrowableKind Throwable(ItemType t)
        {
            switch (t)
            {
                case ItemType.Smoke: return ThrowableKind.Smoke;
                case ItemType.Sticky: return ThrowableKind.Sticky;
                case ItemType.Impulse: return ThrowableKind.Impulse;
                case ItemType.FireBomb: return ThrowableKind.FireBomb;
                case ItemType.Flash: return ThrowableKind.Flash;
                default: return ThrowableKind.Grenade;
            }
        }

        public static ItemType FromThrowable(ThrowableKind k)
        {
            switch (k)
            {
                case ThrowableKind.Smoke: return ItemType.Smoke;
                case ThrowableKind.Sticky: return ItemType.Sticky;
                case ThrowableKind.Impulse: return ItemType.Impulse;
                case ThrowableKind.FireBomb: return ItemType.FireBomb;
                case ThrowableKind.Flash: return ItemType.Flash;
                default: return ItemType.Grenade;
            }
        }

        public static string Title(ItemType t)
        {
            if (IsGun(t))
            {
                GunStats g = CannonSettings.Current.Gun(Gun(t));
                return g != null ? g.title : t.ToString().ToUpperInvariant();
            }
            switch (t)
            {
                case ItemType.AmmoLight: return "LIGHT AMMO";
                case ItemType.AmmoHeavy: return "HEAVY AMMO";
                case ItemType.AmmoShells: return "SHELLS";
                case ItemType.AmmoExplosive: return "ROCKETS";
                case ItemType.Grenade:
                case ItemType.Smoke:
                case ItemType.Sticky:
                case ItemType.Impulse:
                case ItemType.FireBomb:
                case ItemType.Flash:
                    ThrowableStats th = CannonSettings.Current.Throwable(Throwable(t));
                    return th != null ? th.title : t.ToString().ToUpperInvariant();
                case ItemType.Bandage: return "BANDAGES";
                case ItemType.Medkit: return "MEDKIT";
                case ItemType.VestLight: return "LIGHT VEST";
                case ItemType.VestMedium: return "MEDIUM VEST";
                default: return "";
            }
        }

        /// <summary>Loot glow colour index: 0 white, 1 green, 2 blue, 3 purple, 4 gold.</summary>
        public static int Rarity(ItemType t)
        {
            if (IsGun(t))
            {
                GunStats g = CannonSettings.Current.Gun(Gun(t));
                return g != null ? g.rarity : 0;
            }
            if (IsThrowable(t))
            {
                ThrowableStats th = CannonSettings.Current.Throwable(Throwable(t));
                return th != null ? th.rarity : 1;
            }
            switch (t)
            {
                case ItemType.Medkit:
                case ItemType.AmmoExplosive:
                case ItemType.VestMedium: return 2;
                case ItemType.VestLight: return 1;
                default: return 0;
            }
        }
    }

    public struct Pickup
    {
        public NetId id;
        public ItemType type;
        /// <summary>Rounds in a gun's magazine, rounds of ammo, or a count of items.</summary>
        public int amount;
        public Vector3 position;
        /// <summary>A fresh gun from a loot spot also brings one reload of ammo (GDD).</summary>
        public bool fresh;
    }

    /// <summary>Same order as <see cref="ThrowableKind"/>.</summary>
    public enum ProjectileKind : byte { Grenade, Smoke, Sticky, Impulse, FireBomb, Flash }

    public sealed class Projectile
    {
        public NetId id;
        public ProjectileKind kind;
        public NetId owner;
        public Vector3 position, velocity;
        public float explodeAt;
        /// <summary>A sticky charge stuck to a wall or the ground: it stays put and its short fuse runs.</summary>
        public bool stuck;
        /// <summary>A sticky charge stuck to a fighter (session 19): it rides on them, this far from their feet.</summary>
        public NetId stuckTo;
        public Vector3 stuckAt;
    }

    public enum SimEventKind : byte
    {
        /// <summary>
        /// a shooter, pos muzzle, pos2 where it ended (a flying bullet: the wall it will stop at), item gun, flags 1 = an
        /// instant hit on a fighter, 2 = a flying bullet, value its speed in dm/s (its fighter hit comes later as a Hit).
        /// </summary>
        Shot,
        /// <summary>a attacker, b victim, value damage, pos where, flags 1 head shot, 2 armour took it, 4 blast, 8 zone.</summary>
        Hit,
        /// <summary>a attacker (None for the zone), b victim, item gun (0 fists or blast), value placement.</summary>
        Knockout,
        /// <summary>a owner, pos centre, value radius in decimetres.</summary>
        Explosion,
        /// <summary>a pickup, item type, value amount, pos.</summary>
        PickupAdded,
        /// <summary>a pickup, b the fighter who took it (None when it just went).</summary>
        PickupRemoved,
        /// <summary>a fighter, pos from, pos2 aim point, value flight time in ticks, item the cannon.</summary>
        Launched,
        /// <summary>a fighter, pos.</summary>
        Landed,
        /// <summary>a fighter, b projectile, pos from, pos2 target.</summary>
        Thrown,
        /// <summary>a fighter, item gun.</summary>
        Reload,
        /// <summary>a fighter, value 1 bandage, 2 medkit, 3 vest.</summary>
        Healed,
        /// <summary>a puncher, b who was hit (None for a miss), pos.</summary>
        Punch,
        /// <summary>value the new match phase.</summary>
        Phase,
        /// <summary>value the zone phase that starts closing (1..5).</summary>
        ZoneClosing,
        /// <summary>a the winner (None if nobody is left).</summary>
        MatchOver,
        /// <summary>Brawl: a fighter back in their cannon after a knockout.</summary>
        Respawned,
        /// <summary>a fighter climbed into a cannon from the deck, item the cannon, pos the cannon.</summary>
        Boarded,
        /// <summary>M3: a smoke cloud, a owner, pos centre, value radius in decimetres, item its seconds.</summary>
        Smoke,
        /// <summary>
        /// Session 19: a parked car changed state, value the car (<see cref="MatchSim.Cars"/>), item its <see cref="CarStage"/>,
        /// a who did it, pos its middle (its blast is an Explosion event of its own).
        /// </summary>
        Car,
        /// <summary>Session 19: a fire bomb's patch of fire, a owner, pos centre, value radius in decimetres, item its seconds.</summary>
        Fire,
        /// <summary>Session 19: a flash, a owner, pos where, value radius in decimetres, item the seconds it blinds for (tenths).</summary>
        Flash,
        /// <summary>Session 19: a crate or barrier shot to bits, value its place in <see cref="MapLayout.BreakableProps"/>, item its PropKind, a who, pos its middle. Its solid is off from now on (state, like a pickup).</summary>
        Broke
    }

    /// <summary>How broken a parked car is (session 19). Only the changes travel, as Car events.</summary>
    public enum CarStage : byte
    {
        Whole,
        /// <summary>Under carSmokeShare of its health: smoke from the bonnet.</summary>
        Smoking,
        /// <summary>Under carBurnShare: on fire, and it blows up after carBurnSeconds.</summary>
        Burning,
        /// <summary>Blown up: a burnt wreck that is still cover.</summary>
        Wreck
    }

    /// <summary>Something that happened in a tick, for effects, sounds and the kill feed. Plain data (GDD rule).</summary>
    public struct SimEvent
    {
        public SimEventKind kind;
        public NetId a, b;
        public Vector3 pos, pos2;
        public int value;
        public byte item;
        public byte flags;
    }
}
