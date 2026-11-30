using System;

namespace CannonCity
{
    /// <summary>
    /// The network id of anything that changes during a match: fighters, cars, pickups, projectiles (GDD rule).
    /// Handed out by the authority's simulation; 0 means none. Snapshots and events refer to things only by this id.
    /// </summary>
    [Serializable]
    public readonly struct NetId : IEquatable<NetId>
    {
        public readonly uint Value;

        public NetId(uint value) => Value = value;

        public static readonly NetId None = default;
        public bool IsValid => Value != 0;

        public bool Equals(NetId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is NetId other && Equals(other);
        public override int GetHashCode() => (int)Value;
        public static bool operator ==(NetId a, NetId b) => a.Value == b.Value;
        public static bool operator !=(NetId a, NetId b) => a.Value != b.Value;
        public override string ToString() => "#" + Value;
    }
}
