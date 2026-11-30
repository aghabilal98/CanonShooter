using System;

public interface IPlatformAdapter
{
    PlatformType Platform { get; }
    void Initialize();
    void GameLoadingFinished();
    void GameplayStart();
    void GameplayStop();
    void CommercialBreak(Action onComplete);
    void RewardedBreak(Action<bool> onComplete);
    void HappyTime();
}
