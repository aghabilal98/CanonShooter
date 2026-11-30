using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// CrazyGames platform adapter utilizing the official CrazyGames SDK (CrazySDK).
/// Supports midgame interstitials, rewarded ads, and gameplay lifecycle hooks.
/// </summary>
public class CrazyGamesAdapter : IPlatformAdapter
{
    public PlatformType Platform => PlatformType.CrazyGames;

    private readonly PlatformManager manager;

    public CrazyGamesAdapter(PlatformManager manager)
    {
        this.manager = manager;
    }

    public void Initialize()
    {
        CrazyGames.CrazySDK.Init(() =>
        {
            Debug.Log("[CrazyGamesAdapter] Official CrazyGames SDK initialized successfully.");
        });
    }

    public void GameLoadingFinished()
    {
        // CrazyGames SDK handles loading state during SDK initialization
    }

    // Every CrazySDK call throws until Init's callback has run, so calls made before that are skipped
    private static bool Ready => CrazyGames.CrazySDK.IsInitialized;

    public void GameplayStart()
    {
        if (Ready) CrazyGames.CrazySDK.Game.GameplayStart();
    }

    public void GameplayStop()
    {
        if (Ready) CrazyGames.CrazySDK.Game.GameplayStop();
    }

    /// <summary>
    /// CrazyGames analytics: the context (level, mode, plane...) is attached to player feedback and reports
    /// on the developer portal. Set it when a level starts, clear it when the player leaves the level.
    /// </summary>
    public void SetGameContext(Dictionary<string, string> context)
    {
        if (Ready) CrazyGames.CrazySDK.Game.SetGameContext(context);
    }

    public void ClearGameContext()
    {
        if (Ready) CrazyGames.CrazySDK.Game.ClearGameContext();
    }

    public void CommercialBreak(Action onComplete)
    {
        if (!Ready)
        {
            manager.OnCommercialBreakComplete();
            return;
        }

        CrazyGames.CrazySDK.Ad.RequestAd(
            CrazyGames.CrazyAdType.Midgame,
            adStarted: () =>
            {
                manager.OnAdStarted();
            },
            adError: (error) =>
            {
                Debug.LogWarning($"[CrazyGames] Midgame ad failed/blocked: {error}");
                manager.OnCommercialBreakComplete();
            },
            adFinished: () =>
            {
                manager.OnCommercialBreakComplete();
            }
        );
    }

    public void RewardedBreak(Action<bool> onComplete)
    {
        if (!Ready)
        {
            manager.OnRewardedBreakComplete("0");
            return;
        }

        CrazyGames.CrazySDK.Ad.RequestAd(
            CrazyGames.CrazyAdType.Rewarded,
            adStarted: () =>
            {
                manager.OnAdStarted();
            },
            adError: (error) =>
            {
                Debug.LogWarning($"[CrazyGames] Rewarded ad failed/blocked: {error}");
                manager.OnRewardedBreakComplete("0");
            },
            adFinished: () =>
            {
                manager.OnRewardedBreakComplete("1");
            }
        );
    }

    public void HappyTime()
    {
        if (Ready) CrazyGames.CrazySDK.Game.HappyTime();
    }
}
