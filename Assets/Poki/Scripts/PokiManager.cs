using System;
using UnityEngine;

/// <summary>
/// PokiManager facade for backwards-compatibility.
/// Delegates all lifecycle events and ad break requests to the unified PlatformManager,
/// allowing the game to run on Poki, CrazyGames, or GamePix without code changes.
/// </summary>
public class PokiManager : MonoBehaviour
{
    public static PokiManager Instance { get; private set; }

    /// <summary>True between gameplayStart and gameplayStop.</summary>
    public bool IsGameplayActive => PlatformManager.Instance != null && PlatformManager.Instance.IsGameplayActive;

    /// <summary>True from the moment a break is requested until it finishes.</summary>
    public bool IsAdPlaying => PlatformManager.Instance != null && PlatformManager.Instance.IsAdPlaying;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject(nameof(PokiManager));
        DontDestroyOnLoad(go);
        go.AddComponent<PokiManager>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void OnFirstSceneLoaded()
    {
        if (Instance != null) Instance.GameLoadingFinished();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void GameLoadingFinished()
    {
        if (PlatformManager.Instance != null)
            PlatformManager.Instance.GameLoadingFinished();
    }

    public void GameplayStart()
    {
        if (PlatformManager.Instance != null)
            PlatformManager.Instance.GameplayStart();
    }

    public void GameplayStop()
    {
        if (PlatformManager.Instance != null)
            PlatformManager.Instance.GameplayStop();
    }

    public void CommercialBreak(Action onComplete)
    {
        if (PlatformManager.Instance != null)
            PlatformManager.Instance.CommercialBreak(onComplete);
        else
            onComplete?.Invoke();
    }

    public void RewardedBreak(Action<bool> onComplete)
    {
        if (PlatformManager.Instance != null)
            PlatformManager.Instance.RewardedBreak(onComplete);
        else
            onComplete?.Invoke(false);
    }

    // Callbacks from WebGL bridge
    public void OnPokiAdStarted()
    {
        PlatformManager.Instance?.OnAdStarted();
    }

    public void OnPokiCommercialBreakComplete()
    {
        PlatformManager.Instance?.OnCommercialBreakComplete();
    }

    public void OnPokiRewardedBreakComplete(string result)
    {
        PlatformManager.Instance?.OnRewardedBreakComplete(result);
    }
}
