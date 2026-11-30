using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Unified manager for WebGL platforms (Poki, CrazyGames, GamePix).
/// Automatically initialized before scenes load, handles gameplay lifecycle hooks,
/// audio/time scale muting during ads, and routes calls to the active platform SDK.
/// </summary>
public class PlatformManager : MonoBehaviour
{
    public static PlatformManager Instance { get; private set; }

    [Header("Current Platform")]
    [SerializeField] private PlatformType activePlatform = PlatformType.Poki;

    public PlatformType CurrentPlatform => activePlatform;
    public bool IsGameplayActive { get; private set; }
    public bool IsAdPlaying { get; private set; }

    private IPlatformAdapter adapter;
    private bool loadingFinishedSent;
    private bool resumeGameplayAfterBreak;
    private bool pausedForAd;
    private float timeScaleBeforeAd = 1f;
    private bool systemPaused;
    private bool systemAudioOff;
    private float timeScaleBeforeSystemPause = 1f;
    private EventSystem blockedEventSystem;
    private Action commercialBreakCallback;
    private Action<bool> rewardedBreakCallback;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject(nameof(PlatformManager));
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<PlatformManager>();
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
        ResolvePlatformAndAdapter();
    }

    private void ResolvePlatformAndAdapter()
    {
#if PLATFORM_POKI
        activePlatform = PlatformType.Poki;
        adapter = new PokiAdapter(this);
#elif PLATFORM_CRAZYGAMES
        activePlatform = PlatformType.CrazyGames;
        adapter = new CrazyGamesAdapter(this);
#elif PLATFORM_GAMEPIX
        activePlatform = PlatformType.GamePix;
        adapter = new GamePixAdapter(this);
#elif PLATFORM_WEB
        activePlatform = PlatformType.Web;
        adapter = new WebAdapter(this);
#elif PLATFORM_YOUTUBE
        activePlatform = PlatformType.YouTube;
        adapter = new YouTubePlayablesAdapter(this);
#else
        // Fallback / Default (e.g. when no symbols set yet or testing in Editor)
        activePlatform = PlatformType.Poki;
        adapter = new PokiAdapter(this);
#endif
        Debug.Log($"[PlatformManager] Platform: {activePlatform}");
    }

    private void Start()
    {
        // The SDK is started here, not from Awake: this object is created by a BeforeSceneLoad bootstrap, and
        // CrazySDK runs its own BeforeSceneLoad hook (in no guaranteed order) that resets its init state and runs
        // the sitelock. Initialising before that hook wiped the pending init and tripped the sitelock (code 4);
        // CrazyGames' docs say not to call CrazySDK.Init from RuntimeInitializeOnLoadMethod code for this reason.
        adapter.Initialize();
        Debug.Log($"[PlatformManager] Initialized for platform: {activePlatform}");
    }

    // ---------------------------------------------------------------- Lifecycle Hooks

    public void GameLoadingFinished()
    {
        if (loadingFinishedSent) return;
        loadingFinishedSent = true;
        Debug.Log($"[PlatformManager] GameLoadingFinished ({activePlatform})");
        adapter?.GameLoadingFinished();
    }

    public void GameplayStart()
    {
        if (IsAdPlaying)
        {
            resumeGameplayAfterBreak = true;
            return;
        }

        if (IsGameplayActive) return;
        IsGameplayActive = true;
        Debug.Log($"[PlatformManager] GameplayStart ({activePlatform})");
        adapter?.GameplayStart();
    }

    public void GameplayStop()
    {
        if (IsAdPlaying) resumeGameplayAfterBreak = false;
        if (!IsGameplayActive) return;
        IsGameplayActive = false;
        Debug.Log($"[PlatformManager] GameplayStop ({activePlatform})");
        adapter?.GameplayStop();
    }

    public void HappyTime()
    {
        adapter?.HappyTime();
    }

    /// <summary>Custom analytics event for the portal (Poki: PokiSDK.measure; other portals ignore it).</summary>
    public void Measure(string category, string what, string action)
    {
        if (adapter is PokiAdapter poki) poki.Measure(category, what, action);
    }

    /// <summary>What the player is doing right now, e.g. level and mode (CrazyGames: SDK.game.setGameContext).</summary>
    public void SetGameContext(System.Collections.Generic.Dictionary<string, string> context)
    {
        if (adapter is CrazyGamesAdapter crazy) crazy.SetGameContext(context);
    }

    public void ClearGameContext()
    {
        if (adapter is CrazyGamesAdapter crazy) crazy.ClearGameContext();
    }

    /// <summary>The portal's cloud save read at startup (YouTube Playables), or empty when there is none.</summary>
    public string LoadCloudSave()
    {
        return adapter is YouTubePlayablesAdapter youTube ? youTube.LoadCloudSave() : string.Empty;
    }

    public void SaveCloud(string json)
    {
        if (adapter is YouTubePlayablesAdapter youTube) youTube.SaveCloud(json);
    }

    /// <summary>A score for the portal's engagement features (YouTube Playables: sendScore).</summary>
    public void SendScore(int value)
    {
        if (adapter is YouTubePlayablesAdapter youTube) youTube.SendScore(value);
    }

    // ---------------------------------------------------------------- Ads

    public void ShowInterstitial(Action onComplete)
    {
        CommercialBreak(onComplete);
    }

    public void CommercialBreak(Action onComplete)
    {
        if (IsAdPlaying)
        {
            Debug.LogWarning($"[{activePlatform}] Commercial break ignored: another break is currently running.");
            return;
        }

        commercialBreakCallback = onComplete;
        BeginBreak();
        Debug.Log($"[PlatformManager] Commercial break requested ({activePlatform})");

#if !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
        // Automatically bridge to Mobile Ads Hub on mobile builds if present
        try
        {
            var mobileAdsType = Type.GetType("MobileAdsHub.MobileAdsManager, Assembly-CSharp");
            if (mobileAdsType != null)
            {
                var instanceProp = mobileAdsType.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                var instance = instanceProp?.GetValue(null);
                if (instance != null)
                {
                    var showMethod = mobileAdsType.GetMethod("ShowInterstitial", new Type[] { typeof(Action) });
                    if (showMethod != null)
                    {
                        showMethod.Invoke(instance, new object[] { (Action)(() => OnCommercialBreakComplete()) });
                        return;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[PlatformManager] Mobile Ads bridge attempt: {ex.Message}");
        }
#endif

#if UNITY_EDITOR
        StartCoroutine(SimulateBreak(() => OnCommercialBreakComplete()));
#else
        adapter.CommercialBreak(onComplete);
#endif
    }

    public void ShowRewarded(Action<bool> onComplete)
    {
        RewardedBreak(onComplete);
    }

    public void RewardedBreak(Action<bool> onComplete)
    {
        if (IsAdPlaying)
        {
            Debug.LogWarning($"[{activePlatform}] Rewarded break ignored: another break is currently running.");
            return;
        }

        rewardedBreakCallback = onComplete;
        BeginBreak();
        Debug.Log($"[PlatformManager] Rewarded break requested ({activePlatform})");

#if !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
        // Automatically bridge to Mobile Ads Hub on mobile builds if present
        try
        {
            var mobileAdsType = Type.GetType("MobileAdsHub.MobileAdsManager, Assembly-CSharp");
            if (mobileAdsType != null)
            {
                var instanceProp = mobileAdsType.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                var instance = instanceProp?.GetValue(null);
                if (instance != null)
                {
                    var showMethod = mobileAdsType.GetMethod("ShowRewarded", new Type[] { typeof(Action<bool>) });
                    if (showMethod != null)
                    {
                        showMethod.Invoke(instance, new object[] { (Action<bool>)((bool rewarded) => OnRewardedBreakComplete(rewarded ? "1" : "0")) });
                        return;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[PlatformManager] Mobile Ads bridge attempt: {ex.Message}");
        }
#endif

#if UNITY_EDITOR
        StartCoroutine(SimulateBreak(() => OnRewardedBreakComplete("1")));
#else
        adapter.RewardedBreak(onComplete);
#endif
    }

    // ---------------------------------------------------------------- Break Flow Management

    private void BeginBreak()
    {
        IsAdPlaying = true;
        resumeGameplayAfterBreak = IsGameplayActive;
        // Captured at request time: the CrazyGames SDK zeroes Time.timeScale before its adStarted callback
        // and restores it before adFinished, so reading it in OnAdStarted would restore a frozen game
        timeScaleBeforeAd = Time.timeScale;

        if (IsGameplayActive)
        {
            IsGameplayActive = false;
            adapter?.GameplayStop();
        }

        blockedEventSystem = EventSystem.current;
        if (blockedEventSystem != null) blockedEventSystem.enabled = false;
    }

    private void EndBreak()
    {
        if (pausedForAd)
        {
            Time.timeScale = timeScaleBeforeAd;
            pausedForAd = false;
            ApplyAudioPause();
        }

        if (blockedEventSystem != null) blockedEventSystem.enabled = true;
        blockedEventSystem = null;

        IsAdPlaying = false;

        if (resumeGameplayAfterBreak)
        {
            resumeGameplayAfterBreak = false;
            GameplayStart();
        }
    }

    // ---------------------------------------------------------------- Callbacks from WebGL Bridges

    public void OnAdStarted()
    {
        if (!IsAdPlaying || pausedForAd) return;
        pausedForAd = true;
        Time.timeScale = 0f;
        ApplyAudioPause();
        Debug.Log($"[PlatformManager] Ad started: Game paused & muted ({activePlatform})");
    }

    public void OnCommercialBreakComplete()
    {
        Debug.Log($"[PlatformManager] Commercial break finished ({activePlatform})");
        EndBreak();
        Action callback = commercialBreakCallback;
        commercialBreakCallback = null;
        callback?.Invoke();
    }

    public void OnRewardedBreakComplete(string result)
    {
        bool withReward = result == "1";
        Debug.Log($"[PlatformManager] Rewarded break finished, reward = {withReward} ({activePlatform})");
        EndBreak();
        Action<bool> callback = rewardedBreakCallback;
        rewardedBreakCallback = null;
        callback?.Invoke(withReward);
    }

    // ---------------------------------------------------------------- Host pause / audio (YouTube Playables)

    /// <summary>The host page paused the game (YouTube: player left the playable); freeze time and audio.</summary>
    public void OnSystemPause()
    {
        if (systemPaused) return;
        systemPaused = true;
        timeScaleBeforeSystemPause = Time.timeScale;
        Time.timeScale = 0f;
        ApplyAudioPause();
        Debug.Log($"[PlatformManager] System pause ({activePlatform})");
    }

    public void OnSystemResume()
    {
        if (!systemPaused) return;
        systemPaused = false;
        Time.timeScale = timeScaleBeforeSystemPause;
        ApplyAudioPause();
        Debug.Log($"[PlatformManager] System resume ({activePlatform})");
    }

    /// <summary>The host's own sound switch ("1" = on); kept apart from the game's mute button (AudioListener.volume).</summary>
    public void OnSystemAudio(string enabled)
    {
        systemAudioOff = enabled != "1";
        ApplyAudioPause();
    }

    private void ApplyAudioPause()
    {
        AudioListener.pause = pausedForAd || systemPaused || systemAudioOff;
    }

    // Alternate naming callbacks for compatibility
    public void OnPokiAdStarted() => OnAdStarted();
    public void OnPokiCommercialBreakComplete() => OnCommercialBreakComplete();
    public void OnPokiRewardedBreakComplete(string result) => OnRewardedBreakComplete(result);
    public void OnCrazyGamesAdStarted() => OnAdStarted();
    public void OnCrazyGamesCommercialBreakComplete() => OnCommercialBreakComplete();
    public void OnCrazyGamesRewardedBreakComplete(string result) => OnRewardedBreakComplete(result);

    // ---------------------------------------------------------------- Editor Simulation

#if UNITY_EDITOR
    private IEnumerator SimulateBreak(Action finish)
    {
        yield return new WaitForSecondsRealtime(0.25f);
        finish();
    }
#endif
}
