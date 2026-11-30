using System;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// YouTube Playables (bridge: Assets/Plugins/YouTubePlayablesBridge.jslib, template: WebGLTemplates/YouTube).
/// The template loads the SDK, calls firstFrameReady and reads the cloud save before Unity starts; this adapter sends
/// gameReady, cloud saves, scores, and routes YouTube's pause/resume/audio switches to PlatformManager.
/// Ads go through ytgame.ads: commercial breaks request an interstitial, rewarded breaks a rewarded ad.
/// </summary>
public class YouTubePlayablesAdapter : IPlatformAdapter
{
    public PlatformType Platform => PlatformType.YouTube;

    private readonly PlatformManager manager;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern void YTJS_GameReady();
    [DllImport("__Internal")] private static extern void YTJS_RegisterSystemCallbacks();
    [DllImport("__Internal")] private static extern string YTJS_GetLoadedSave();
    [DllImport("__Internal")] private static extern void YTJS_SaveData(string json);
    [DllImport("__Internal")] private static extern void YTJS_SendScore(int value);
    [DllImport("__Internal")] private static extern void YTJS_LogError(string message);
    [DllImport("__Internal")] private static extern void YTJS_RequestInterstitialAd();
    [DllImport("__Internal")] private static extern void YTJS_RequestRewardedAd(string rewardId);
#endif

    /// <summary>Reward id passed to requestRewardedAd; set by the game before each rewarded break (e.g. "revive").</summary>
    public static string RewardId = "reward";

    public YouTubePlayablesAdapter(PlatformManager manager)
    {
        this.manager = manager;
    }

    public void Initialize()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        YTJS_RegisterSystemCallbacks();
        Application.logMessageReceived += (message, stackTrace, type) =>
        {
            if (type == LogType.Exception) YTJS_LogError(message);
        };
#endif
    }

    public void GameLoadingFinished()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        YTJS_GameReady();
#endif
    }

    public void GameplayStart()
    {
    }

    public void GameplayStop()
    {
    }

    public void CommercialBreak(Action onComplete)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        manager.OnAdStarted();
        YTJS_RequestInterstitialAd();
#else
        manager.OnCommercialBreakComplete();
#endif
    }

    public void RewardedBreak(Action<bool> onComplete)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        manager.OnAdStarted();
        YTJS_RequestRewardedAd(RewardId);
#else
        manager.OnRewardedBreakComplete("1");
#endif
    }

    public void HappyTime()
    {
    }

    /// <summary>The save YouTube returned before the game started, or empty.</summary>
    public string LoadCloudSave()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return YTJS_GetLoadedSave();
#else
        return string.Empty;
#endif
    }

    public void SaveCloud(string json)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        YTJS_SaveData(json);
#endif
    }

    public void SendScore(int value)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        YTJS_SendScore(value);
#endif
    }
}
