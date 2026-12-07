using System;
using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// The authority's half of the net session: runs the <see cref="MatchSim"/> and the bots, takes each player's
    /// inputs, and sends every player their snapshots and the events. Offline it talks to the client in the same
    /// game through the Local backend, so this exact path is what online play will run (GDD).
    /// </summary>
    public sealed class MatchHost
    {
        private sealed class Player
        {
            public PeerId peer;
            public string playerId, name;
            public bool newPlayer;
            public int fighter = -1;
            public readonly List<FighterInput> pending = new List<FighterInput>(8);
            public uint lastQueued;
            public FighterInput last;
            /// <summary>What their camera shows round their fighter (fair sight), null until their game says.</summary>
            public Vector2[] view;
        }

        private readonly INetBackend _backend;
        private readonly NetWriter _w = new NetWriter();
        private readonly List<Player> _players = new List<Player>();
        private BotDirector _bots;
        private int _snapshotCounter;

        public MatchSim Sim { get; private set; }
        public int MatchNumber { get; private set; }
        /// <summary>Bytes sent in the last second (for the dev net line).</summary>
        public int BytesPerSecond { get; private set; }
        private int _bytesThisSecond;
        private float _byteClock;

        public event Action<string> PlayerJoined;

        public MatchHost(INetBackend backend) => _backend = backend;

        public int Players => _players.Count;

        public void Receive(PeerId from, NetMsg type, ref NetReader r)
        {
            switch (type)
            {
                case NetMsg.Hello:
                {
                    byte version = r.Byte();
                    string id = r.String(), name = r.String();
                    bool newPlayer = r.Bool();
                    if (!r.Ok || version != NetProtocol.Version) return;
                    Player p = Find(from);
                    if (p == null)
                    {
                        p = new Player { peer = from };
                        _players.Add(p);
                    }
                    p.playerId = id;
                    p.name = string.IsNullOrEmpty(name) ? "Player" : name;
                    p.newPlayer = newPlayer;
                    PlayerJoined?.Invoke(p.name);
                    break;
                }
                case NetMsg.Input:
                {
                    Player p = Find(from);
                    if (p == null) return;
                    int n = r.Byte();
                    for (int k = 0; k < n && k < 8; k++)
                    {
                        FighterInput input = NetProtocol.ReadInput(ref r);
                        if (!r.Ok) break;
                        if (input.seq <= p.lastQueued) continue;
                        p.pending.Add(input);
                        p.lastQueued = input.seq;
                    }
                    break;
                }
                case NetMsg.View:
                {
                    Player p = Find(from);
                    if (p == null) return;
                    Vector2[] view = NetProtocol.ReadView(ref r);
                    if (!r.Ok || view.Length < 3) return;
                    p.view = view;
                    if (Sim != null && p.fighter >= 0 && p.fighter < Sim.Fighters.Count) Sim.Fighters[p.fighter].view = view;
                    break;
                }
            }
        }

        private Player Find(PeerId peer)
        {
            for (int i = 0; i < _players.Count; i++)
                if (_players[i].peer == peer) return _players[i];
            return null;
        }

        /// <summary>
        /// Starts a match: the players who said hello take the first seats, bots with player-style names take the
        /// rest (GDD), everyone gets a welcome. The previous match, if any, is dropped. <paramref name="tutorial"/>: the
        /// first-match training instead, the players and one practice enemy (MatchSim.Tutorial.cs).
        /// </summary>
        public void StartMatch(ulong seed, float lobbySeconds, bool tutorial = false)
        {
            CannonSettings cfg = CannonSettings.Current;
            Sim = new MatchSim(seed, cfg, lobbySeconds);
            _bots = new BotDirector(Sim);
            MatchNumber++;
            MatchRandom names = new MatchRandom(seed ^ 0x4E414D45UL);
            bool newPlayer = false;
            foreach (Player p in _players)
            {
                Fighter mine = Sim.AddFighter(p.name, false, BotSkill.Regular);
                mine.view = p.view;
                p.fighter = mine.index;
                p.pending.Clear();
                p.last = default;
                newPlayer |= p.newPlayer;
            }
            HashSet<string> taken = new HashSet<string>();
            foreach (Player p in _players) taken.Add(p.name);
            int seats = Mathf.Min(Mathf.Max(cfg.lobbySize, _players.Count), MapLayout.CannonCount);
            if (tutorial)
            {
                // The training: one practice enemy and nobody else
                Fighter dummy = Sim.AddFighter(string.IsNullOrEmpty(cfg.tutorialEnemyName) ? "PRACTICE DUMMY" : cfg.tutorialEnemyName, true, BotSkill.Rookie);
                _bots.Add(dummy, BotPersonality.Careful);
                Sim.SetTutorial(dummy);
                seats = 0;
            }
            while (Sim.Fighters.Count < seats)
            {
                string name = BotNames.Make(ref names);
                if (!taken.Add(name)) continue;
                BotSkill skill = BotDirector.PickSkill(ref names, cfg, newPlayer);
                Fighter f = Sim.AddFighter(name, true, skill);
                _bots.Add(f, (BotPersonality)names.Range(0, 4));
            }
            Sim.Begin();
            foreach (Player p in _players) SendWelcome(p);
            SendEvents();
        }

        private void SendWelcome(Player p)
        {
            CannonSettings cfg = CannonSettings.Current;
            _w.Reset(NetMsg.Welcome);
            _w.Byte(NetProtocol.Version);
            _w.ULong(Sim.seed);
            _w.Byte((byte)p.fighter);
            _w.Float(Sim.lobbySeconds);
            _w.UInt(Sim.Tick);
            _w.Byte((byte)Sim.tickRate);
            _w.Byte((byte)MatchNumber);
            _w.Byte((byte)Sim.Fighters.Count);
            foreach (Fighter f in Sim.Fighters)
            {
                _w.String(f.name);
                // Bots count as players (owner): the flag only reaches the client when a portal needs BOT tags
                _w.Bool(f.isBot && cfg.labelBots);
            }
            // The training: the client lays out no loot from the seed and works out the steps
            _w.Bool(Sim.Tutorial);
            Send(p.peer, NetChannel.Reliable);
        }

        /// <summary>One simulation tick: inputs in, bots think, rules run, events and (every few ticks) snapshots out.</summary>
        public void Tick(float realDeltaTime)
        {
            if (Sim == null) return;
            foreach (Player p in _players)
            {
                if (p.fighter < 0 || p.fighter >= Sim.Fighters.Count) continue;
                // A client running ahead (a burst after a stall) is caught up rather than buffered further
                if (p.pending.Count > 8) p.pending.RemoveRange(0, p.pending.Count - 3);
                if (p.pending.Count > 0)
                {
                    p.last = p.pending[0];
                    p.pending.RemoveAt(0);
                }
                Fighter f = Sim.Fighters[p.fighter];
                f.input = p.last;
                f.lastSeq = p.last.seq;
            }
            _bots.Think();
            Sim.Step();
            _bots.Observe(Sim.Events);
            SendEvents();

            CannonSettings cfg = CannonSettings.Current;
            int every = Mathf.Max(1, Mathf.RoundToInt(Sim.tickRate / (float)Mathf.Max(1, cfg.snapshotRate)));
            if (++_snapshotCounter >= every)
            {
                _snapshotCounter = 0;
                foreach (Player p in _players) SendSnapshot(p);
            }

            _byteClock += realDeltaTime;
            if (_byteClock >= 1f)
            {
                BytesPerSecond = _bytesThisSecond;
                _bytesThisSecond = 0;
                _byteClock = 0f;
            }
        }

        private void SendEvents()
        {
            List<SimEvent> events = Sim.Events;
            if (events.Count == 0) return;
            int i = 0;
            while (i < events.Count)
            {
                // Split big ticks (a match start, a piñata) into packets of a sensible size
                _w.Reset(NetMsg.Events);
                _w.UInt(Sim.Tick);
                int n = Mathf.Min(events.Count - i, 60);
                _w.Byte((byte)n);
                for (int k = 0; k < n; k++) NetProtocol.Write(_w, events[i + k]);
                i += n;
                foreach (Player p in _players) Send(p.peer, NetChannel.Reliable);
            }
            events.Clear();
        }

        private void SendSnapshot(Player p)
        {
            _w.Reset(NetMsg.Snapshot);
            _w.UInt(Sim.Tick);
            Fighter me = p.fighter >= 0 && p.fighter < Sim.Fighters.Count ? Sim.Fighters[p.fighter] : null;
            _w.UInt(me != null ? me.lastSeq : 0);
            _w.Byte((byte)Sim.Phase);
            _w.UInt(Sim.PhaseEndTick);
            _w.Byte((byte)Sim.AliveCount);
            _w.VarUInt(Sim.Winner.Value);
            _w.Byte((byte)Sim.Fighters.Count);
            foreach (Fighter f in Sim.Fighters) NetProtocol.Write(_w, ToSnap(f));
            if (me != null) NetProtocol.Write(_w, ToPrivate(me));
            _w.Byte((byte)Mathf.Min(255, Sim.Projectiles.Count));
            for (int k = 0; k < Sim.Projectiles.Count && k < 255; k++)
            {
                Projectile pr = Sim.Projectiles[k];
                _w.VarUInt(pr.id.Value);
                _w.Byte((byte)pr.kind);
                _w.Pos(pr.position);
            }
            Send(p.peer, NetChannel.Unreliable);
        }

        private SnapFighter ToSnap(Fighter f)
        {
            SnapFlags flags = SnapFlags.None;
            if (f.Crouched) flags |= SnapFlags.Crouched;
            if (f.motion.Has(MotionFlags.Sprinting)) flags |= SnapFlags.Sprinting;
            if (f.motion.Has(MotionFlags.Grounded)) flags |= SnapFlags.Grounded;
            if (f.motion.Has(MotionFlags.Flung)) flags |= SnapFlags.Flung;
            if (f.Reloading) flags |= SnapFlags.Reloading;
            if (f.Healing) flags |= SnapFlags.Healing;
            if (Sim.Time < f.protectedUntil) flags |= SnapFlags.Protected;
            if (f.input.Has(InputButtons.Aim)) flags |= SnapFlags.Aiming;
            if (f.mode == FighterMode.Ground && Sim.Time < f.stunnedUntil) flags |= SnapFlags.Down;
            if (f.emote != 0) flags |= SnapFlags.Emote;
            if (f.motion.Has(MotionFlags.Board)) flags |= SnapFlags.Board;
            flags |= ParkourFlags(f.motion);
            // Where a cannon is aimed, or where a flight comes down (the steered spot): the dots on the cannon view
            Vector3 aim = f.mode == FighterMode.Cannon ? f.input.Target : f.mode == FighterMode.Flying ? f.flight.Landing(Sim.map.collision) : Vector3.zero;
            return new SnapFighter
            {
                index = (byte)f.index,
                mode = f.mode,
                flags = flags,
                position = f.motion.position,
                yaw = f.yaw,
                health = (byte)Mathf.Clamp(Mathf.CeilToInt(f.health), 0, 255),
                armour = (byte)Mathf.Clamp(Mathf.CeilToInt(f.armour), 0, 255),
                gun = f.ActiveGun,
                kills = (byte)Mathf.Clamp(f.knockouts, 0, 255),
                deaths = (byte)Mathf.Clamp(f.deaths, 0, 255),
                cannon = (byte)f.cannon,
                aim = new Vector2(aim.x, aim.z),
                emote = f.emote
            };
        }

        /// <summary>The parkour states as snapshot bits, for everyone's animation.</summary>
        public static SnapFlags ParkourFlags(in FighterMotion motion)
        {
            MotionFlags m = motion.flags;
            SnapFlags s = SnapFlags.None;
            Vector3 run = new Vector3(motion.velocity.x, 0f, motion.velocity.z);
            if ((m & MotionFlags.WallRun) != 0 && Vector3.Cross(run, motion.WallDirection).y < 0f) s |= SnapFlags.WallLeft;
            if ((m & MotionFlags.WallRun) != 0) s |= SnapFlags.WallRun;
            if ((m & MotionFlags.WallClimb) != 0) s |= SnapFlags.WallClimb;
            if ((m & MotionFlags.Hanging) != 0) s |= SnapFlags.Hanging;
            if ((m & MotionFlags.Climbing) != 0) s |= SnapFlags.Climbing;
            if ((m & MotionFlags.Ladder) != 0) s |= SnapFlags.Ladder;
            // Getting on from the roof: both bits (never together otherwise)
            if ((m & MotionFlags.LadderTop) != 0) s |= SnapFlags.Ladder | SnapFlags.Climbing;
            return s;
        }

        private PrivateState ToPrivate(Fighter f)
        {
            GunStats gun = Sim.cfg.Gun(f.ActiveGun);
            return new PrivateState
            {
                velocity = f.motion.velocity,
                motionFlags = f.motion.flags,
                wall = f.motion.wall,
                parkourTimer = f.motion.timer,
                ledge = f.motion.ledge,
                cooldown = f.motion.cooldown,
                activeSlot = f.activeSlot,
                gun0 = f.guns[0],
                gun1 = f.guns[1],
                gun2 = f.guns[2],
                ammoLight = f.ammo[(int)AmmoKind.Light],
                ammoHeavy = f.ammo[(int)AmmoKind.Heavy],
                ammoShells = f.ammo[(int)AmmoKind.Shells],
                ammoExplosive = f.ammo[(int)AmmoKind.Explosive],
                throwableKind = f.throwableKind,
                throwables = f.throwables,
                bandages = f.bandages,
                medkits = f.medkits,
                reload01 = f.Reloading && gun != null ? Mathf.InverseLerp(f.reloadStart, f.reloadEnd, Sim.Time) : 0f,
                heal01 = f.Healing ? Mathf.InverseLerp(f.healStart, f.healEnd, Sim.Time) : 0f,
                healKind = f.healKind,
                knockouts = f.knockouts,
                damage = Mathf.RoundToInt(f.damageDealt),
                placement = f.placement,
                stunned = Sim.Time < f.stunnedUntil,
                knockedOutBy = f.knockedOutBy,
                flightTarget = f.mode == FighterMode.Flying ? f.flight.Landing(Sim.map.collision) : Vector3.zero
            };
        }

        private void Send(PeerId to, NetChannel channel)
        {
            _bytesThisSecond += _w.Length;
            _backend.Send(to, _w.Buffer, 0, _w.Length, channel);
        }
    }
}
