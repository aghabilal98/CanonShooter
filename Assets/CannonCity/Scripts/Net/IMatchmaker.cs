using System;

namespace CannonCity
{
    public enum MatchmakingState
    {
        Idle,
        Searching,
        Found,
        Failed
    }

    public sealed class MatchRequest
    {
        /// <summary>Fighters in the match, people and bots (CannonSettings.lobbySize).</summary>
        public int lobbySize = 16;
        /// <summary>Seconds to wait for people before the match starts and bots take the empty seats (GDD: 10).</summary>
        public float waitSeconds = 10f;
        /// <summary>Make a private room (friends join by code or invite link).</summary>
        public bool privateRoom;
        /// <summary>Join this friend's room instead of searching (from an invite link), or null.</summary>
        public string roomCode;
    }

    /// <summary>Where a search stands. The last report of a search is Found or Failed.</summary>
    public sealed class MatchProgress
    {
        public MatchmakingState state;
        public RoomInfo room;
        /// <summary>People in the room so far (this player included).</summary>
        public int humans;
        /// <summary>Fighters the match will have; seats people do not take go to bots.</summary>
        public int seats;
        public float secondsWaited;
        public string error;
    }

    /// <summary>Finds or creates a lobby and says when the match can start (GDD: fill with bots after 10 s).</summary>
    public interface IMatchmaker
    {
        MatchmakingState State { get; }
        /// <summary>Starts a search; <paramref name="onProgress"/> is called as it goes, last with Found or Failed.</summary>
        void Find(MatchRequest request, Action<MatchProgress> onProgress);
        void Cancel();
    }
}
