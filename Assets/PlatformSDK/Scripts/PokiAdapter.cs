using System;
using System.Runtime.InteropServices;
using UnityEngine;

public class PokiAdapter : IPlatformAdapter
{
    public PlatformType Platform => PlatformType.Poki;

    private readonly PlatformManager manager;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern void PokiJS_GameLoadingFinished();
    [DllImport("__Internal")] private static extern void PokiJS_GameplayStart();
    [DllImport("__Internal")] private static extern void PokiJS_GameplayStop();
    [DllImport("__Internal")] private static extern void PokiJS_CommercialBreak(string callbackObject);
    [DllImport("__Internal")] private static extern void PokiJS_RewardedBreak(string callbackObject);
    [DllImport("__Internal")] private static extern void PokiJS_Measure(string category, string what, string action);
#endif

    public PokiAdapter(PlatformManager manager)
    {
        this.manager = manager;
    }

    public void Initialize()
    {
    }

    public void GameLoadingFinished()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        PokiJS_GameLoadingFinished();
#endif
    }

    public void GameplayStart()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        PokiJS_GameplayStart();
#endif
    }

    public void GameplayStop()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        PokiJS_GameplayStop();
#endif
    }

    public void CommercialBreak(Action onComplete)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        PokiJS_CommercialBreak(manager.gameObject.name);
#else
        manager.OnCommercialBreakComplete();
#endif
    }

    public void RewardedBreak(Action<bool> onComplete)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        PokiJS_RewardedBreak(manager.gameObject.name);
#else
        manager.OnRewardedBreakComplete("0");
#endif
    }

    public void HappyTime()
    {
    }

    /// <summary>Custom analytics event (PokiSDK.measure). No-op outside WebGL builds.</summary>
    public void Measure(string category, string what, string action)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        PokiJS_Measure(category ?? "", what ?? "", action ?? "");
#endif
    }
}
