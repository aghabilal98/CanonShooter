using System;
using System.Collections.Generic;

namespace CannonCity
{
    /// <summary>
    /// A backend finds rooms and moves bytes; it knows nothing about the game (GDD "Multiplayer and modular backends").
    /// The net session (join, input, snapshot and event messages) sits on top of it, so swapping the backend never
    /// touches gameplay code. Single-threaded: callbacks and events fire from <see cref="Tick"/> on the main thread.
    /// </summary>
    public interface INetBackend : IDisposable
    {
        NetBackendKind Kind { get; }
        NetState State { get; }
        /// <summary>The current room, or null when not in one.</summary>
        RoomInfo Room { get; }
        PeerId LocalPeer { get; }
        /// <summary>True when this game runs the match simulation (offline, or the host of a peer-to-peer room).</summary>
        bool IsHost { get; }
        /// <summary>The other peers in the room (not this one).</summary>
        IReadOnlyList<PeerId> Peers { get; }

        event Action<PeerId> PeerJoined;
        event Action<PeerId> PeerLeft;
        /// <summary>The connection to the room was lost (reason for the log and the player).</summary>
        event Action<string> Disconnected;

        void CreateRoom(RoomOptions options, Action<RoomInfo> onDone, Action<string> onError);
        void JoinRoom(string code, Action<RoomInfo> onDone, Action<string> onError);
        /// <summary>Joins an open public room with a free seat, or creates one.</summary>
        void QuickMatch(RoomOptions options, Action<RoomInfo> onDone, Action<string> onError);
        void LeaveRoom();

        /// <summary>Sends <paramref name="count"/> bytes to one peer. The bytes are copied before this returns.</summary>
        void Send(PeerId to, byte[] data, int offset, int count, NetChannel channel);
        /// <summary>Sends to every other peer in the room.</summary>
        void Broadcast(byte[] data, int offset, int count, NetChannel channel);
        /// <summary>The next received message, if any (poll until false every frame).</summary>
        bool TryReceive(out NetPacket packet);
        /// <summary>Round trip to a peer in milliseconds (0 when unknown or local).</summary>
        float PingMs(PeerId peer);

        /// <summary>Pumps the connection: delivers queued callbacks, events and received messages. Call once a frame.</summary>
        void Tick(float realDeltaTime);
    }
}
