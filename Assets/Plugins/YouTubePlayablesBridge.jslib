// YouTube Playables SDK bridge (https://developers.google.com/youtube/gaming/playables).
// The SDK script is loaded by the YouTube WebGL template before any game code; firstFrameReady() and the
// cloud-save read (window.__ytSaveData) also happen there, before Unity starts.
mergeInto(LibraryManager.library, {

  YTJS_GameReady: function () {
    try {
      if (window.ytgame) window.ytgame.game.gameReady();
    } catch (e) {
      console.warn("[YouTube] gameReady failed", e);
    }
  },

  // Pause/resume and audio switches from YouTube go to PlatformManager.OnSystemPause/OnSystemResume/OnSystemAudio
  YTJS_RegisterSystemCallbacks: function () {
    if (!window.ytgame) return;
    try {
      window.ytgame.system.onPause(function () { SendMessage("PlatformManager", "OnSystemPause"); });
      window.ytgame.system.onResume(function () { SendMessage("PlatformManager", "OnSystemResume"); });
      window.ytgame.system.onAudioEnabledChange(function (enabled) {
        SendMessage("PlatformManager", "OnSystemAudio", enabled ? "1" : "0");
      });
      SendMessage("PlatformManager", "OnSystemAudio", window.ytgame.system.isAudioEnabled() ? "1" : "0");
    } catch (e) {
      console.warn("[YouTube] system callbacks failed", e);
    }
  },

  YTJS_GetLoadedSave: function () {
    var data = window.__ytSaveData || "";
    var size = lengthBytesUTF8(data) + 1;
    var buffer = _malloc(size);
    stringToUTF8(data, buffer, size);
    return buffer;
  },

  YTJS_SaveData: function (json) {
    var data = UTF8ToString(json);
    window.__ytSaveData = data;
    if (!window.ytgame) return;
    try {
      Promise.resolve(window.ytgame.game.saveData(data)).catch(function (e) {
        console.warn("[YouTube] saveData failed", e);
      });
    } catch (e) {
      console.warn("[YouTube] saveData threw", e);
    }
  },

  // Ads: the result goes back to PlatformManager once. A promise that never settles is cut off after 90 s so the
  // game (paused and input-blocked during the break) cannot hang.
  YTJS_RequestInterstitialAd: function () {
    var done = false;
    function finish() {
      if (done) return;
      done = true;
      SendMessage("PlatformManager", "OnCommercialBreakComplete");
    }
    setTimeout(finish, 90000);
    try {
      if (!window.ytgame || !window.ytgame.ads) { finish(); return; }
      Promise.resolve(window.ytgame.ads.requestInterstitialAd()).catch(function (e) {
        console.warn("[YouTube] interstitial failed", e);
      }).then(finish);
    } catch (e) {
      console.warn("[YouTube] interstitial threw", e);
      finish();
    }
  },

  YTJS_RequestRewardedAd: function (rewardId) {
    var id = UTF8ToString(rewardId);
    var done = false;
    function finish(granted) {
      if (done) return;
      done = true;
      SendMessage("PlatformManager", "OnRewardedBreakComplete", granted ? "1" : "0");
    }
    setTimeout(function () { finish(false); }, 90000);
    try {
      if (!window.ytgame || !window.ytgame.ads) { finish(false); return; }
      Promise.resolve(window.ytgame.ads.requestRewardedAd(id)).then(function (result) {
        // Only an explicit "not rewarded" answer withholds the reward; a failed or skipped ad rejects
        var denied = result === false || (result && typeof result === "object" && result.rewarded === false);
        finish(!denied);
      }).catch(function (e) {
        console.warn("[YouTube] rewarded ad failed", e);
        finish(false);
      });
    } catch (e) {
      console.warn("[YouTube] rewarded ad threw", e);
      finish(false);
    }
  },

  YTJS_SendScore: function (value) {
    if (!window.ytgame) return;
    try {
      Promise.resolve(window.ytgame.engagement.sendScore({ value: value })).catch(function (e) {
        console.warn("[YouTube] sendScore failed", e);
      });
    } catch (e) {
      console.warn("[YouTube] sendScore threw", e);
    }
  },

  YTJS_LogError: function (message) {
    try {
      if (window.ytgame) window.ytgame.health.logError(UTF8ToString(message));
    } catch (e) {
    }
  }
});
