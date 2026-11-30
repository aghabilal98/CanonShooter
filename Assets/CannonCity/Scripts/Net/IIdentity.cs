using System;

namespace CannonCity
{
    /// <summary>Who the player is on this backend: a stable id and the name other players see.</summary>
    public interface IIdentity
    {
        /// <summary>Stable for this player on this backend (a portal account, or a guest id kept on this device).</summary>
        string PlayerId { get; }
        string DisplayName { get; }
        /// <summary>No account behind the id (it is lost with the browser's storage).</summary>
        bool IsGuest { get; }
        event Action Changed;
        /// <summary>Asks for a new display name; backends that take names from an account may ignore it.</summary>
        void SetDisplayName(string name);
    }
}
