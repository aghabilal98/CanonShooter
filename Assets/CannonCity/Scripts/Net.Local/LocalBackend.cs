using System;
using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// The offline backend: the authority and the client run in the same game, with no sockets. This player is the
    /// only peer and the host; a message sent to <see cref="LocalPeer"/> comes back on a later poll, so the net
    /// session runs the same code path as online (GDD: tested from M1). Rooms are never shared, so joining someone
    /// else's code fails. A built-in lag and packet-loss simulator (CannonSettings simLatencyMs, simJitterMs,
    /// simLossPercent, or ?lag=, ?jitter=, ?loss= on a web build) tests prediction offline: unreliable messages are
    /// dropped, reliable ones arrive a round trip late instead, in order.
    /// </summary>
    public sealed class LocalBackend : INetBackend
    {
        private struct InFlight
        {
            public float at;
            public NetPacket packet;
        }

        private static readonly IReadOnlyList<PeerId> NoPeers = new PeerId[0];
        private readonly List<InFlight> _inFlight = new List<InFlight>();
        private readonly Queue<NetPacket> _inbox = new Queue<NetPacket>();
        private readonly Queue<Action> _callbacks = new Queue<Action>();
        private readonly System.Random _codes = new System.Random();
        private readonly System.Random _net = new System.Random(1234);
        private float _clock, _lastReliableAt;

        public NetBackendKind Kind => NetBackendKind.Local;
        public NetState State { get; private set; } = NetState.Offline;
        public RoomInfo Room { get; private set; }
        public PeerId LocalPeer { get; } = new PeerId(1);
        public bool IsHost => true;
        public IReadOnlyList<PeerId> Peers => NoPeers;

        /// <summary>Simulated round trip (ms), jitter either way (ms) and loss (percent).</summary>
        public float LatencyMs { get; set; }
        public float JitterMs { get; set; }
        public float LossPercent { get; set; }
        /// <summary>Unreliable messages dropped so far (for the dev net line).</summary>
        public int Dropped { get; private set; }

        public event Action<PeerId> PeerJoined { add { } remove { } }
        public event Action<PeerId> PeerLeft { add { } remove { } }
        public event Action<string> Disconnected { add { } remove { } }

        public LocalBackend()
        {
            CannonSettings cfg = CannonSettings.Current;
            LatencyMs = UrlFloat("lag", cfg.simLatencyMs);
            JitterMs = UrlFloat("jitter", cfg.simJitterMs);
            LossPercent = Mathf.Clamp(UrlFloat("loss", cfg.simLossPercent), 0f, 90f);
            if (LatencyMs > 0f || LossPercent > 0f)
                Debug.Log($"[CannonCity] Local backend simulating {LatencyMs:0} ms round trip, ±{JitterMs:0} ms jitter, {LossPercent:0.#}% loss");
        }

        private static float UrlFloat(string key, float fallback)
        {
            string url = Application.absoluteURL;
            if (string.IsNullOrEmpty(url)) return fallback;
            int q = url.IndexOf('?');
            if (q < 0) return fallback;
            foreach (string part in url.Substring(q + 1).Split('&'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0 || part.Substring(0, eq) != key) continue;
                if (float.TryParse(part.Substring(eq + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                    return Mathf.Max(0f, v);
            }
            return fallback;
        }

        public void CreateRoom(RoomOptions options, Action<RoomInfo> onDone, Action<string> onError)
        {
            LeaveRoom();
            Room = new RoomInfo
            {
                code = NewCode(),
                capacity = options != null ? Mathf.Max(1, options.capacity) : 1,
                isPrivate = options != null && options.isPrivate,
                host = LocalPeer
            };
            State = NetState.InRoom;
            RoomInfo room = Room;
            // Like a real backend, the answer arrives on a later Tick, never inside the call
            _callbacks.Enqueue(() => onDone?.Invoke(room));
        }

        public void JoinRoom(string code, Action<RoomInfo> onDone, Action<string> onError)
        {
            if (Room != null && string.Equals(code, Room.code, StringComparison.OrdinalIgnoreCase))
            {
                RoomInfo room = Room;
                _callbacks.Enqueue(() => onDone?.Invoke(room));
                return;
            }
            _callbacks.Enqueue(() => onError?.Invoke("Offline: there are no other rooms to join"));
        }

        public void QuickMatch(RoomOptions options, Action<RoomInfo> onDone, Action<string> onError) =>
            CreateRoom(options, onDone, onError);

        public void LeaveRoom()
        {
            Room = null;
            State = NetState.Offline;
            _inbox.Clear();
            _inFlight.Clear();
        }

        public void Send(PeerId to, byte[] data, int offset, int count, NetChannel channel)
        {
            if (State != NetState.InRoom || to != LocalPeer || data == null) return;
            // Each message goes one way: half the round trip, plus jitter
            float delay = LatencyMs * 0.0005f;
            if (JitterMs > 0f) delay += (float)(_net.NextDouble() * 2.0 - 1.0) * JitterMs * 0.001f;
            bool lost = LossPercent > 0f && _net.NextDouble() * 100.0 < LossPercent;
            if (lost && channel == NetChannel.Unreliable)
            {
                Dropped++;
                return;
            }
            if (lost) delay += Mathf.Max(0.05f, LatencyMs * 0.001f); // resent after a round trip
            float at = _clock + Mathf.Max(0f, delay);
            if (channel == NetChannel.Reliable)
            {
                // Reliable messages keep their order
                at = Mathf.Max(at, _lastReliableAt);
                _lastReliableAt = at;
            }
            byte[] copy = new byte[count];
            Buffer.BlockCopy(data, offset, copy, 0, count);
            _inFlight.Add(new InFlight { at = at, packet = new NetPacket { from = LocalPeer, channel = channel, data = copy, length = count } });
        }

        public void Broadcast(byte[] data, int offset, int count, NetChannel channel)
        {
            // No other peers offline
        }

        public bool TryReceive(out NetPacket packet)
        {
            if (_inbox.Count > 0)
            {
                packet = _inbox.Dequeue();
                return true;
            }
            packet = default;
            return false;
        }

        public float PingMs(PeerId peer) => LatencyMs;

        public void Tick(float realDeltaTime)
        {
            _clock += Mathf.Max(0f, realDeltaTime);
            int n = _callbacks.Count;
            for (int i = 0; i < n; i++) _callbacks.Dequeue()?.Invoke();
            // Deliver what is due, oldest first (a stable pass keeps same-time messages in order)
            while (true)
            {
                int best = -1;
                for (int i = 0; i < _inFlight.Count; i++)
                    if (_inFlight[i].at <= _clock && (best < 0 || _inFlight[i].at < _inFlight[best].at)) best = i;
                if (best < 0) break;
                _inbox.Enqueue(_inFlight[best].packet);
                _inFlight.RemoveAt(best);
            }
        }

        public void Dispose()
        {
            LeaveRoom();
            _callbacks.Clear();
        }

        private string NewCode()
        {
            const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZ";
            char[] c = new char[4];
            for (int i = 0; i < c.Length; i++) c[i] = letters[_codes.Next(letters.Length)];
            return new string(c);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            NetBackends.Register(NetBackendKind.Local, () =>
            {
                LocalBackend backend = new LocalBackend();
                return new NetServices(backend, new LocalMatchmaker(backend), new LocalIdentity(), new LocalInvite());
            });
        }
    }
}
