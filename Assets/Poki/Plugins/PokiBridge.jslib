// Bridge between Unity (PokiManager.cs) and the Poki HTML5 SDK.
// The SDK itself is loaded and initialised by the "Poki" WebGL template (Assets/WebGLTemplates/Poki/index.html).
// Every function is safe to call when the SDK is missing (e.g. blocked by an adblocker):
// commercial breaks finish immediately and rewarded breaks report "no reward".
var PokiBridge = {

  PokiJS_GameLoadingFinished: function () {
    try {
      if (window.PokiSDK) window.PokiSDK.gameLoadingFinished();
    } catch (e) {
      console.warn('[Poki] gameLoadingFinished failed', e);
    }
  },

  // Custom analytics event (Poki for Developers dashboard). Skipped when the SDK or measure() is missing.
  PokiJS_Measure: function (categoryPtr, whatPtr, actionPtr) {
    try {
      if (!window.PokiSDK || typeof window.PokiSDK.measure !== 'function') return;
      var category = UTF8ToString(categoryPtr), what = UTF8ToString(whatPtr), action = UTF8ToString(actionPtr);
      window.PokiSDK.measure(category, what || undefined, action || undefined);
    } catch (e) {
      console.warn('[Poki] measure failed', e);
    }
  },

  PokiJS_GameplayStart: function () {
    try {
      if (window.PokiSDK) window.PokiSDK.gameplayStart();
    } catch (e) {
      console.warn('[Poki] gameplayStart failed', e);
    }
  },

  PokiJS_GameplayStop: function () {
    try {
      if (window.PokiSDK) window.PokiSDK.gameplayStop();
    } catch (e) {
      console.warn('[Poki] gameplayStop failed', e);
    }
  },

  PokiJS_CommercialBreak: function (callbackObjectPtr) {
    var callbackObject = UTF8ToString(callbackObjectPtr);
    var finished = false;
    var done = function () {
      if (finished) return;
      finished = true;
      SendMessage(callbackObject, 'OnPokiCommercialBreakComplete');
    };
    var adStarted = function () {
      SendMessage(callbackObject, 'OnPokiAdStarted');
    };

    if (!window.PokiSDK) { done(); return; }
    try {
      window.PokiSDK.commercialBreak(adStarted)
        .then(done)
        ['catch'](function (e) { console.warn('[Poki] commercialBreak failed', e); done(); });
    } catch (e) {
      console.warn('[Poki] commercialBreak failed', e);
      done();
    }
  },

  PokiJS_RewardedBreak: function (callbackObjectPtr) {
    var callbackObject = UTF8ToString(callbackObjectPtr);
    var finished = false;
    var done = function (withReward) {
      if (finished) return;
      finished = true;
      SendMessage(callbackObject, 'OnPokiRewardedBreakComplete', withReward ? '1' : '0');
    };
    var adStarted = function () {
      SendMessage(callbackObject, 'OnPokiAdStarted');
    };

    if (!window.PokiSDK) { done(false); return; }
    try {
      window.PokiSDK.rewardedBreak(adStarted)
        .then(function (withReward) { done(!!withReward); })
        ['catch'](function (e) { console.warn('[Poki] rewardedBreak failed', e); done(false); });
    } catch (e) {
      console.warn('[Poki] rewardedBreak failed', e);
      done(false);
    }
  }
};

mergeInto(LibraryManager.library, PokiBridge);
