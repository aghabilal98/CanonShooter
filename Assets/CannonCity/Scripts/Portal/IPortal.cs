using System;

namespace CannonCity
{
    /// <summary>
    /// Money and platform: ads, gameplay start and stop, portal analytics. Kept apart from players and rooms
    /// (<c>INetBackend</c>), so Poki's ads can sit beside a Playgama or server backend (GDD).
    /// </summary>
    public interface IPortal
    {
        /// <summary>Portal name for logs and events: Poki, CrazyGames, YouTube, GamePix, Web, or None.</summary>
        string Name { get; }
        /// <summary>False where rewarded buttons must be hidden (no ad network).</summary>
        bool RewardedAdsAvailable { get; }
        bool IsAdPlaying { get; }
        void GameplayStart();
        void GameplayStop();
        /// <summary>A big moment (a match won): CrazyGames celebrates it, the others ignore it.</summary>
        void HappyTime();
        /// <summary>An interstitial between matches; never before the session's first match.</summary>
        void CommercialBreak(Action onComplete);
        /// <summary>A rewarded video; true only when it was watched through.</summary>
        void RewardedBreak(string placement, Action<bool> onResult);
        void Measure(string category, string what, string action);
    }

    /// <summary>The web portals, through <see cref="WebPortalBridge"/> (the portal is picked by the build's define).</summary>
    public sealed class WebPortal : IPortal
    {
        public string Name => PlatformManager.Instance != null ? PlatformManager.Instance.CurrentPlatform.ToString() : "None";
        public bool RewardedAdsAvailable => WebPortalBridge.RewardedAdsAvailable;
        public bool IsAdPlaying => WebPortalBridge.IsAdPlaying;
        public void GameplayStart() => WebPortalBridge.NotifyGameplayStart();
        public void GameplayStop() => WebPortalBridge.NotifyGameplayStop();
        public void HappyTime() => WebPortalBridge.NotifyHappyTime();
        public void CommercialBreak(Action onComplete) => WebPortalBridge.CommercialBreak(onComplete);
        public void RewardedBreak(string placement, Action<bool> onResult) => WebPortalBridge.ShowRewardedAd(placement, onResult);
        public void Measure(string category, string what, string action) => WebPortalBridge.Measure(category, what, action);
    }

    public static class Portals
    {
        /// <summary>The portal this build talks to.</summary>
        public static IPortal Current { get; } = new WebPortal();
    }
}
