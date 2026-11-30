using System;

/// <summary>
/// Plain web build with no portal SDK (hosts that only take the files, e.g. Yoola).
/// There are no ads: breaks finish at once and rewarded breaks grant the reward, so Revive and 2X COINS still work.
/// </summary>
public class WebAdapter : IPlatformAdapter
{
    public PlatformType Platform => PlatformType.Web;

    private readonly PlatformManager manager;

    public WebAdapter(PlatformManager manager)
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
        manager.OnCommercialBreakComplete();
    }

    public void RewardedBreak(Action<bool> onComplete)
    {
        manager.OnRewardedBreakComplete("1");
    }

    public void HappyTime()
    {
    }
}
