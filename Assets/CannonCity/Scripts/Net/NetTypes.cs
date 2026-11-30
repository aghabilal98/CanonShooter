using System;

namespace CannonCity
{
    /// <summary>A player's connection in a room, as the backend numbers it. 0 means none.</summary>
    [Serializable]
    public readonly struct PeerId : IEquatable<PeerId>
    {
        public readonly int Value;

        public PeerId(int value) => Value = value;

        public static readonly PeerId None = default;
        public bool IsValid => Value != 0;

        public bool Equals(PeerId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is PeerId other && Equals(other);
        public override int GetHashCode() => Value;
        public static bool operator ==(PeerId a, PeerId b) => a.Value == b.Value;
        public static bool operator !=(PeerId a, PeerId b) => a.Value != b.Value;
        public override string ToString() => "peer " + Value;
    }

    /// <summary>Reliable (ordered, resent: joins, events) or unreliable (latest wins: inputs, snapshots).</summary>
    public enum NetChannel : byte
    {
        Reliable,
        Unreliable
    }

    public enum NetState
    {
        Offline,
        Connecting,
        InRoom,
        Failed
    }

    /// <summary>One message received from a peer. <see cref="data"/> belongs to the receiver.</summary>
    public struct NetPacket
    {
        public PeerId from;
        public NetChannel channel;
        public byte[] data;
        public int length;
    }

    /// <summary>What a new room should be.</summary>
    public sealed class RoomOptions
    {
        /// <summary>Seats for people (bots fill the rest of the lobby on the authority).</summary>
        public int capacity = 16;
        /// <summary>Private rooms are joined only by code or invite link, never by quick match.</summary>
        public bool isPrivate;
    }

    /// <summary>The room the backend put us in.</summary>
    public sealed class RoomInfo
    {
        /// <summary>Short code friends type or get in an invite link.</summary>
        public string code;
        public int capacity;
        public bool isPrivate;
        /// <summary>The peer that runs the match simulation (the authority).</summary>
        public PeerId host;
    }
}
