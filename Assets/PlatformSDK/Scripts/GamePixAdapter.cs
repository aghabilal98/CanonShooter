using System;
using UnityEngine;

public class GamePixAdapter : IPlatformAdapter
{
    public PlatformType Platform => PlatformType.GamePix;

    private readonly PlatformManager manager;

    public GamePixAdapter(PlatformManager manager)
    {
        this.manager = manager;
    }

    public void Initialize()
    {
    }

    public void GameLoadingFinished()
    {
    }

    public void GameplayStart()
    {
    }

    public void GameplayStop()
    {
    }

    public void CommercialBreak(Action onComplete)
    {
#if PLATFORM_GAMEPIX
        manager.OnAdStarted();
        GamePix.Gpx.Ads.InterstitialAd(
            onSuccess: () => manager.OnCommercialBreakComplete(),
            onFail: () => manager.OnCommercialBreakComplete()
        );
#else
        manager.OnCommercialBreakComplete();
#endif
    }

    public void RewardedBreak(Action<bool> onComplete)
    {
#if PLATFORM_GAMEPIX
        manager.OnAdStarted();
        GamePix.Gpx.Ads.RewardAd(
            onSuccess: () => manager.OnRewardedBreakComplete("1"),
            onFail: () => manager.OnRewardedBreakComplete("0")
        );
#else
        manager.OnRewardedBreakComplete("0");
#endif
    }

    public void HappyTime()
    {
#if PLATFORM_GAMEPIX
        GamePix.Gpx.Events.HappyMoment();
#endif
    }
}
