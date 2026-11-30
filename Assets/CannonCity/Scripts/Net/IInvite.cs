using System;

namespace CannonCity
{
    /// <summary>Invite links for private rooms, where the backend or portal offers them.</summary>
    public interface IInvite
    {
        bool Supported { get; }
        /// <summary>The room code this game was opened with (someone's invite link), or null.</summary>
        string LaunchRoomCode { get; }
        /// <summary>Makes a link that opens the game in this room; null when not supported.</summary>
        void CreateInvite(string roomCode, Action<string> onLink);
    }
}
