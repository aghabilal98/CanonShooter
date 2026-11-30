using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// The player's half of the net session (GDD "Game client"): sends one input per tick, predicts its own fighter
    /// on foot with the same <see cref="FighterMotor"/> the authority runs and corrects it when snapshots arrive,
    /// draws everyone else 100 ms in the past between two snapshots, keeps the pickups in step from the seed and the
    /// events, and works the zone out from the seed. Presentation reads this and nothing else.
    /// </summary>
    public sealed class MatchClient
    {
        private sealed class Snap
        {
            public uint tick, ack;
            public MatchPhase phase;
            public uint phaseEnd;
            public int alive;
            public NetId winner;
            public int count;
            public readonly SnapFighter[] fighters = new SnapFighter[64];
            public PrivateState me;
            public int projCount;
            public readonly SnapProjectile[] projectiles = new SnapProjectile[32];
        }

        public struct RosterEntry
        {
            public string name;
            public bool botTag;
        }

        private const int History = 64;
        private readonly INetBackend _backend;
        private readonly NetWriter _w = new NetWriter();
        private readonly Snap[] _snaps = new Snap[32];
        private int _snapCount, _latest = -1;
        private readonly FighterInput[] _inputs = new FighterInput[History];
        private uint _seq;
        private float _clock;
        private bool _clockStarted;
        private readonly List<SimEvent> _heldEvents = new List<SimEvent>(64);
        private readonly List<uint> _heldTicks = new List<uint>(64);

        public bool InMatch { get; private set; }
        public int MatchNumber { get; private set; }
        public ulong Seed { get; private set; }
        public int MyIndex { get; private set; } = -1;
        public NetId MyId => new NetId((uint)(MyIndex + 1));
        public float LobbySeconds { get; private set; }
        public int TickRate { get; private set; } = 30;
        public RosterEntry[] Roster { get; private set; } = new RosterEntry[0];
        public MapLayout Map => MapLayout.Map1;
        public Zone Zone { get; private set; }
        public readonly Dictionary<uint, Pickup> Pickups = new Dictionary<uint, Pickup>();

        /// <summary>Everyone as drawn this frame (interpolated; the own fighter predicted on foot).</summary>
        public SnapFighter[] Fighters { get; private set; } = new SnapFighter[0];
        public int FighterCount { get; private set; }
        public readonly List<SnapProjectile> Projectiles = new List<SnapProjectile>(16);
        /// <summary>Events whose time has come, for effects, sounds and the kill feed; the reader clears it.</summary>
        public readonly List<SimEvent> Events = new List<SimEvent>(64);

        public MatchPhase Phase { get; private set; }
        public uint PhaseEndTick { get; private set; }
        public int Alive { get; private set; }
        public NetId Winner { get; private set; }
        public PrivateState Me { get; private set; }
        public bool HasSnapshot => _latest >= 0;
        public uint LatestTick => _latest >= 0 ? _snaps[_latest].tick : 0;
        /// <summary>The tick others are drawn at (the newest tick minus the interpolation delay).</summary>
        public float RenderTick { get; private set; }
        /// <summary>The newest authority tick, advanced smoothly between snapshots.</summary>
        public float ClockTick => _clock;
        public float SecondsLeftInPhase => PhaseEndTick > 0 ? Mathf.Max(0f, (PhaseEndTick - _clock) / TickRate) : 0f;
        public float MatchClock => MatchSim.MatchClockAt(_clock / TickRate, LobbySeconds, CannonSettings.Current);
        public ZoneState ZoneNow => Zone != null ? Zone.Evaluate(MatchClock) : default;

        /// <summary>Distance of the last prediction correction (m), for the dev net line.</summary>
        public float LastCorrection { get; private set; }
        public FighterMotion Predicted => _predicted;
        private FighterMotion _predicted;
        private Vector3 _smoothing;
        private float _myYaw;

        public MatchClient(INetBackend backend)
        {
            _backend = backend;
            for (int i = 0; i < _snaps.Length; i++) _snaps[i] = new Snap();
        }

        public void Hello(string playerId, string name, bool newPlayer)
        {
            _w.Reset(NetMsg.Hello);
            _w.Byte(NetProtocol.Version);
            _w.String(playerId);
            _w.String(name);
            _w.Bool(newPlayer);
            SendToHost(NetChannel.Reliable);
        }

        public void Receive(NetMsg type, ref NetReader r)
        {
            switch (type)
            {
                case NetMsg.Welcome: ReadWelcome(ref r); break;
                case NetMsg.Events: ReadEvents(ref r); break;
                case NetMsg.Snapshot: ReadSnapshot(ref r); break;
            }
        }

        private void ReadWelcome(ref NetReader r)
        {
            if (r.Byte() != NetProtocol.Version) return;
            Seed = r.ULong();
            MyIndex = r.Byte();
            LobbySeconds = r.Float();
            uint tick = r.UInt();
            TickRate = Mathf.Max(10, (int)r.Byte());
            MatchNumber = r.Byte();
            int n = r.Byte();
            RosterEntry[] roster = new RosterEntry[n];
            for (int i = 0; i < n; i++) roster[i] = new RosterEntry { name = r.String(), botTag = r.Bool() };
            if (!r.Ok) return;
            Roster = roster;
            Zone = new Zone(Seed, CannonSettings.Current);
            Pickups.Clear();
            foreach (Pickup p in LootSystem.SpawnInitial(Map, Seed, CannonSettings.Current)) Pickups[p.id.Value] = p;
            _snapCount = 0;
            _latest = -1;
            _clock = tick;
            _clockStarted = false;
            _heldEvents.Clear();
            _heldTicks.Clear();
            Events.Clear();
            Projectiles.Clear();
            Fighters = new SnapFighter[n];
            FighterCount = 0;
            Phase = MatchPhase.Lobby;
            Me = default;
            _predicted = default;
            _smoothing = Vector3.zero;
            InMatch = true;
        }

        private void ReadEvents(ref NetReader r)
        {
            if (!InMatch) return;
            uint tick = r.UInt();
            int n = r.Byte();
            for (int i = 0; i < n; i++)
            {
                SimEvent e = NetProtocol.ReadEvent(ref r);
                if (!r.Ok) break;
                // Pickups change at once (they are state); the rest waits for its moment in the drawn past,
                // except the player's own actions, which show as soon as they arrive
                if (e.kind == SimEventKind.PickupAdded)
                    Pickups[e.a.Value] = new Pickup { id = e.a, type = (ItemType)e.item, amount = e.value, position = e.pos };
                else if (e.kind == SimEventKind.PickupRemoved)
                    Pickups.Remove(e.a.Value);
                bool mine = e.a == MyId || e.b == MyId;
                if (mine || e.kind == SimEventKind.Phase || e.kind == SimEventKind.MatchOver || !_clockStarted) Events.Add(e);
                else
                {
                    _heldEvents.Add(e);
                    _heldTicks.Add(tick);
                }
            }
        }

        private void ReadSnapshot(ref NetReader r)
        {
            if (!InMatch) return;
            uint tick = r.UInt();
            if (_latest >= 0 && tick <= _snaps[_latest].tick) return; // late or duplicate (unreliable channel)
            int slot = (_latest + 1) % _snaps.Length;
            Snap s = _snaps[slot];
            s.tick = tick;
            s.ack = r.UInt();
            s.phase = (MatchPhase)r.Byte();
            s.phaseEnd = r.UInt();
            s.alive = r.Byte();
            s.winner = new NetId(r.VarUInt());
            s.count = Mathf.Min(r.Byte(), s.fighters.Length);
            for (int i = 0; i < s.count; i++) s.fighters[i] = NetProtocol.ReadFighter(ref r);
            s.me = NetProtocol.ReadPrivate(ref r);
            s.projCount = Mathf.Min(r.Byte(), s.projectiles.Length);
            for (int i = 0; i < s.projCount; i++)
                s.projectiles[i] = new SnapProjectile { id = r.VarUInt(), kind = (ProjectileKind)r.Byte(), position = r.Pos() };
            if (!r.Ok) return;

            _latest = slot;
            _snapCount = Mathf.Min(_snapCount + 1, _snaps.Length);
            Phase = s.phase;
            PhaseEndTick = s.phaseEnd;
            Alive = s.alive;
            Winner = s.winner;
            Me = s.me;
            if (!_clockStarted || Mathf.Abs(_clock - tick) > 15f)
            {
                _clock = tick;
                _clockStarted = true;
            }
            else _clock += (tick - _clock) * 0.12f;
            Reconcile(s);
        }

        /// <summary>Back to what the authority says, then the inputs it has not run yet again (GDD: predict and correct).</summary>
        private void Reconcile(Snap s)
        {
            if (MyIndex < 0 || MyIndex >= s.count) return;
            SnapFighter mine = s.fighters[MyIndex];
            FighterMotion server = new FighterMotion { position = mine.position, velocity = s.me.velocity, flags = s.me.motionFlags };
            if (mine.mode != FighterMode.Ground)
            {
                _predicted = server;
                _smoothing = Vector3.zero;
                return;
            }
            Vector3 before = _predicted.position;
            FighterMotion m = server;
            if (_seq - s.ack < History)
                for (uint q = s.ack + 1; q <= _seq; q++) Predict(ref m, _inputs[q % History], s.me);
            LastCorrection = Vector3.Distance(before, m.position);
            // Small errors are smoothed away over a few frames; big ones (a blast, a teleport) snap
            if (LastCorrection < 3f) _smoothing += before - m.position;
            else _smoothing = Vector3.zero;
            _predicted = m;
        }

        private void Predict(ref FighterMotion m, FighterInput input, in PrivateState me)
        {
            if (me.stunned)
            {
                input.moveX = input.moveZ = 0;
                input.buttons = InputButtons.None;
            }
            bool healing = me.healKind != 0;
            FighterMotor.Step(ref m, input, Map.collision, 1f / TickRate, CannonSettings.Current, !healing, !healing);
        }

        /// <summary>Sends this tick's input (with the two before it) and moves the own fighter at once.</summary>
        public void SendInput(FighterInput input)
        {
            if (!InMatch) return;
            input.seq = ++_seq;
            input.viewTick = (ushort)Mathf.Max(0, Mathf.RoundToInt(RenderTick));
            _inputs[_seq % History] = input;
            _myYaw = input.Yaw;
            if (_latest >= 0 && MyIndex >= 0 && MyIndex < _snaps[_latest].count && _snaps[_latest].fighters[MyIndex].mode == FighterMode.Ground)
                Predict(ref _predicted, input, Me);

            _w.Reset(NetMsg.Input);
            int n = (int)Mathf.Min(NetProtocol.InputRedundancy, _seq);
            _w.Byte((byte)n);
            for (uint q = _seq - (uint)n + 1; q <= _seq; q++) NetProtocol.Write(_w, _inputs[q % History]);
            SendToHost(NetChannel.Unreliable);
        }

        /// <summary>Advances the clock and works out what to draw this frame.</summary>
        public void Update(float dt)
        {
            if (!InMatch) return;
            if (_clockStarted) _clock += dt * TickRate;
            float interpTicks = CannonSettings.Current.interpolationMs / 1000f * TickRate;
            RenderTick = _clock - interpTicks;
            _smoothing = Vector3.Lerp(_smoothing, Vector3.zero, 1f - Mathf.Exp(-dt * 12f));

            int keep = 0;
            for (int i = 0; i < _heldEvents.Count; i++)
            {
                if (_heldTicks[i] <= RenderTick + 0.5f) Events.Add(_heldEvents[i]);
                else
                {
                    _heldEvents[keep] = _heldEvents[i];
                    _heldTicks[keep] = _heldTicks[i];
                    keep++;
                }
            }
            _heldEvents.RemoveRange(keep, _heldEvents.Count - keep);
            _heldTicks.RemoveRange(keep, _heldTicks.Count - keep);

            if (_latest < 0) return;
            Interpolate();
        }

        private void Interpolate()
        {
            Snap newest = _snaps[_latest];
            Snap a = null, b = null;
            for (int k = 0; k < _snapCount; k++)
            {
                Snap s = _snaps[(_latest - k + _snaps.Length) % _snaps.Length];
                if (s.tick > RenderTick) b = s;
                else { a = s; break; }
            }
            if (a == null) a = b ?? newest;
            if (b == null) b = a;
            float t = b.tick > a.tick ? Mathf.Clamp01((RenderTick - a.tick) / (b.tick - a.tick)) : 0f;

            int n = Mathf.Min(a.count, b.count);
            if (Fighters.Length < n) Fighters = new SnapFighter[n];
            for (int i = 0; i < n; i++)
            {
                SnapFighter fa = a.fighters[i], fb = b.fighters[i];
                SnapFighter f = t < 0.5f ? fa : fb;
                f.position = (fb.position - fa.position).sqrMagnitude > 64f ? fb.position : Vector3.Lerp(fa.position, fb.position, t);
                f.yaw = Mathf.LerpAngle(fa.yaw, fb.yaw, t);
                Fighters[i] = f;
            }
            // The own fighter: predicted on foot, otherwise straight from the newest snapshot (less delay)
            if (MyIndex >= 0 && MyIndex < n && MyIndex < newest.count)
            {
                SnapFighter me = newest.fighters[MyIndex];
                if (me.mode == FighterMode.Ground)
                {
                    me.position = _predicted.position + _smoothing;
                    me.yaw = _myYaw;
                    me.flags = (me.flags & ~(SnapFlags.Crouched | SnapFlags.Sprinting | SnapFlags.Grounded))
                               | (_predicted.Has(MotionFlags.Crouched) ? SnapFlags.Crouched : 0)
                               | (_predicted.Has(MotionFlags.Sprinting) ? SnapFlags.Sprinting : 0)
                               | (_predicted.Has(MotionFlags.Grounded) ? SnapFlags.Grounded : 0);
                }
                else if (me.mode == FighterMode.Flying || me.mode == FighterMode.Cannon)
                {
                    // Flights are fast: draw them from the clock, between the newest two snapshots, extrapolated a little
                    me = Fighters[MyIndex];
                }
                Fighters[MyIndex] = me;
            }
            FighterCount = n;

            Projectiles.Clear();
            for (int i = 0; i < b.projCount; i++)
            {
                SnapProjectile pb = b.projectiles[i];
                SnapProjectile p = pb;
                for (int k = 0; k < a.projCount; k++)
                    if (a.projectiles[k].id == pb.id)
                    {
                        p.position = Vector3.Lerp(a.projectiles[k].position, pb.position, t);
                        break;
                    }
                Projectiles.Add(p);
            }
        }

        private void SendToHost(NetChannel channel)
        {
            RoomInfo room = _backend.Room;
            PeerId host = room != null && room.host.IsValid ? room.host : _backend.LocalPeer;
            _backend.Send(host, _w.Buffer, 0, _w.Length, channel);
        }

        /// <summary>The roster name of a fighter id, with a BOT tag where a portal needs it.</summary>
        public string NameOf(NetId id)
        {
            int i = (int)id.Value - 1;
            if (i < 0 || i >= Roster.Length) return "";
            return Roster[i].botTag ? Roster[i].name + " [BOT]" : Roster[i].name;
        }
    }

    /// <summary>
    /// Routes the backend's messages to the host and client halves (GDD "Net session"). Offline both halves live in
    /// one game and talk through the Local backend's loopback; online a player's game has only a client, the host's
    /// both.
    /// </summary>
    public sealed class NetSession
    {
        public readonly INetBackend Backend;
        public MatchHost Host { get; private set; }
        public MatchClient Client { get; private set; }

        public NetSession(INetBackend backend, bool host)
        {
            Backend = backend;
            if (host) Host = new MatchHost(backend);
            Client = new MatchClient(backend);
        }

        /// <summary>Delivers everything that arrived. Call once a frame, before the ticks.</summary>
        public void Pump(float realDeltaTime)
        {
            Backend.Tick(realDeltaTime);
            while (Backend.TryReceive(out NetPacket packet))
            {
                if (packet.data == null || packet.length < 1) continue;
                NetMsg type = (NetMsg)packet.data[0];
                NetReader r = new NetReader(packet.data, 1, packet.length);
                switch (type)
                {
                    case NetMsg.Hello:
                    case NetMsg.Input:
                        Host?.Receive(packet.from, type, ref r);
                        break;
                    default:
                        Client.Receive(type, ref r);
                        break;
                }
            }
        }
    }
}
