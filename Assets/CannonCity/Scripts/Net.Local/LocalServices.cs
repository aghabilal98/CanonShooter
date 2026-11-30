using System;
using UnityEngine;

namespace CannonCity
{
    /// <summary>Offline matchmaking: a room of our own at once, every other seat a bot.</summary>
    public sealed class LocalMatchmaker : IMatchmaker
    {
        private readonly LocalBackend _backend;
        private int _search;

        public LocalMatchmaker(LocalBackend backend) => _backend = backend;

        public MatchmakingState State { get; private set; } = MatchmakingState.Idle;

        public void Find(MatchRequest request, Action<MatchProgress> onProgress)
        {
            int search = ++_search;
            int seats = Mathf.Max(1, request != null ? request.lobbySize : CannonSettings.Current.lobbySize);
            State = MatchmakingState.Searching;
            onProgress?.Invoke(new MatchProgress { state = State, humans = 1, seats = seats });
            _backend.CreateRoom(new RoomOptions { capacity = 1, isPrivate = request != null && request.privateRoom },
                room =>
                {
                    if (search != _search) return;
                    State = MatchmakingState.Found;
                    onProgress?.Invoke(new MatchProgress { state = State, room = room, humans = 1, seats = seats });
                },
                error =>
                {
                    if (search != _search) return;
                    State = MatchmakingState.Failed;
                    onProgress?.Invoke(new MatchProgress { state = State, humans = 1, seats = seats, error = error });
                });
        }

        public void Cancel()
        {
            _search++;
            State = MatchmakingState.Idle;
        }
    }

    /// <summary>A guest id and name kept on this device (PlayerPrefs; on the web, keyed by company and product name).</summary>
    public sealed class LocalIdentity : IIdentity
    {
        private const string IdKey = "CannonCity_PlayerId";
        private const string NameKey = "CannonCity_PlayerName";

        public LocalIdentity()
        {
            PlayerId = PlayerPrefs.GetString(IdKey, "");
            if (string.IsNullOrEmpty(PlayerId))
            {
                PlayerId = Guid.NewGuid().ToString("N").Substring(0, 12);
                PlayerPrefs.SetString(IdKey, PlayerId);
            }
            DisplayName = PlayerPrefs.GetString(NameKey, "");
            if (string.IsNullOrEmpty(DisplayName))
            {
                DisplayName = "Player" + UnityEngine.Random.Range(1000, 10000);
                PlayerPrefs.SetString(NameKey, DisplayName);
            }
        }

        public string PlayerId { get; }
        public string DisplayName { get; private set; }
        public bool IsGuest => true;
        public event Action Changed;

        public void SetDisplayName(string name)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name) || name == DisplayName) return;
            DisplayName = name.Length > 16 ? name.Substring(0, 16) : name;
            PlayerPrefs.SetString(NameKey, DisplayName);
            Changed?.Invoke();
        }
    }

    /// <summary>Offline rooms cannot be shared.</summary>
    public sealed class LocalInvite : IInvite
    {
        public bool Supported => false;
        public string LaunchRoomCode => null;
        public void CreateInvite(string roomCode, Action<string> onLink) => onLink?.Invoke(null);
    }
}
