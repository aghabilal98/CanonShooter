using System;
using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// The game's single entry point to the web portal SDKs (Poki, CrazyGames, GamePix). Everything routes through
    /// the shared <see cref="PlatformManager"/> (Assets/PlatformSDK), which picks the portal from the scripting define
    /// set by Build System > Switch Platform, pauses and mutes the game during ads, and simulates ads in the Editor.
    /// Every call is safe without a PlatformManager: gameplay events become no-ops, breaks finish at once.
    /// </summary>
    public static class WebPortalBridge
    {
        // A match has started this session: from then on a break may run (never before the first gameplay)
        private static bool _playedOnce;
        // Real time when the last ad of any kind ended, for pacing interstitials on portals that do not pace them
        private static float _lastAdEnd = -9999f;

        public static bool IsAdPlaying => PlatformManager.Instance != null && PlatformManager.Instance.IsAdPlaying;

        /// <summary>
        /// False on builds without an ad network (the plain Web build): the "watch a video" buttons are hidden there,
        /// because they would hand out their rewards for nothing.
        /// </summary>
        public static bool RewardedAdsAvailable => PlatformManager.Instance == null
            ? Application.isEditor
            : PlatformManager.Instance.CurrentPlatform != PlatformType.Web;

        /// <summary>Poki and CrazyGames decide themselves how often an interstitial may show; the others do not.</summary>
        private static bool PortalPacesBreaks => PlatformManager.Instance != null &&
            (PlatformManager.Instance.CurrentPlatform == PlatformType.Poki || PlatformManager.Instance.CurrentPlatform == PlatformType.CrazyGames);

        public static void NotifyGameplayStart()
        {
            _playedOnce = true;
            if (PlatformManager.Instance != null) PlatformManager.Instance.GameplayStart();
        }

        public static void NotifyGameplayStop()
        {
            if (PlatformManager.Instance != null) PlatformManager.Instance.GameplayStop();
        }

        /// <summary>A big moment (a match won): CrazyGames celebrates it, Poki ignores it.</summary>
        public static void NotifyHappyTime()
        {
            if (PlatformManager.Instance != null) PlatformManager.Instance.HappyTime();
        }

        /// <summary>Portal analytics, e.g. ("level", "3", "complete"). Only Poki records these; CrazyGames tracks
        /// play time from gameplayStart/Stop and uses <see cref="SetGameContext"/>.</summary>
        public static void Measure(string category, string what, string action)
        {
            if (PlatformManager.Instance != null) PlatformManager.Instance.Measure(category, what, action);
        }

        /// <summary>
        /// What the player is in right now, attached to player feedback and reports on the portal
        /// (CrazyGames game context; the other portals ignore it). Set when a match starts, cleared when it ends.
        /// </summary>
        public static void SetGameContext(string mode, string map, int fighters)
        {
            if (PlatformManager.Instance == null) return;
            PlatformManager.Instance.SetGameContext(new Dictionary<string, string>
            {
                { "mode", mode },
                { "map", map },
                { "fighters", fighters.ToString() },
            });
        }

        public static void ClearGameContext()
        {
            if (PlatformManager.Instance != null) PlatformManager.Instance.ClearGameContext();
        }

        /// <summary>A score for the portal, e.g. a Long Shot distance (YouTube Playables sendScore; the others ignore it).</summary>
        public static void SendScore(int score)
        {
            if (PlatformManager.Instance != null) PlatformManager.Instance.SendScore(score);
        }

        /// <summary>The portal's cloud save (YouTube Playables), or empty: then the local PlayerPrefs save is used.</summary>
        public static string LoadCloudSave()
        {
            return PlatformManager.Instance != null ? PlatformManager.Instance.LoadCloudSave() : string.Empty;
        }

        public static void SaveCloud(string json)
        {
            if (PlatformManager.Instance != null) PlatformManager.Instance.SaveCloud(json);
        }

        /// <summary>
        /// Interstitial at a natural break, right before gameplay restarts (PLAY AGAIN, PLAY FOR REAL after the training).
        /// The portals forbid an ad before the very first gameplay, so until a match has started this session
        /// <paramref name="onComplete"/> runs straight away. Poki and CrazyGames rate-limit the rest themselves; on the
        /// other portals the game keeps at least CannonSettings.minSecondsBetweenBreaks since the last ad of any kind.
        /// </summary>
        public static void CommercialBreak(Action onComplete)
        {
            if (!_playedOnce || PlatformManager.Instance == null)
            {
                onComplete?.Invoke();
                return;
            }
            if (!PortalPacesBreaks && Time.realtimeSinceStartup - _lastAdEnd < CannonSettings.Current.minSecondsBetweenBreaks)
            {
                onComplete?.Invoke();
                return;
            }
            PlatformManager.Instance.CommercialBreak(() =>
            {
                _lastAdEnd = Time.realtimeSinceStartup;
                onComplete?.Invoke();
            });
        }

        /// <summary>Rewarded ad. The result is true only when the player watched it through.</summary>
        public static void ShowRewardedAd(string placementTag, Action<bool> onRewardResult)
        {
            Measure("ad", placementTag, "rewarded-request");
            if (PlatformManager.Instance == null)
            {
                // No portal layer (e.g. a scene without bootstrapping): grant in the Editor so the loop stays testable
                onRewardResult?.Invoke(Application.isEditor);
                return;
            }
            YouTubePlayablesAdapter.RewardId = placementTag;
            PlatformManager.Instance.RewardedBreak(rewarded =>
            {
                // A video the player chose to watch also counts towards the pause before the next interstitial
                _lastAdEnd = Time.realtimeSinceStartup;
                if (rewarded) Measure("ad", placementTag, "rewarded-granted");
                onRewardResult?.Invoke(rewarded);
            });
        }
    }
}
