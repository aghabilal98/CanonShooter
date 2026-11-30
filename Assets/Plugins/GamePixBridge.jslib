mergeInto(LibraryManager.library, {
  gpxLog: function (message) {
    var str = UTF8ToString(message);
    console.log('[GamePix] ' + str);
  },

  gpxReady: function (argc, args, projectName, gamePause, gameResume) {
    var name = UTF8ToString(projectName);
    console.log('[GamePix] gpxReady initialized for: ' + name);

    window.GamePix = window.GamePix || {};
    window.GamePix.on = window.GamePix.on || {};

    if (gamePause) {
      window.GamePix.on.pause = function () {
        try {
          {{{ makeDynCall('v', 'gamePause') }}}();
        } catch (e) {
          console.warn('[GamePix] pause callback error:', e);
        }
      };
    }

    if (gameResume) {
      window.GamePix.on.resume = function () {
        try {
          {{{ makeDynCall('v', 'gameResume') }}}();
        } catch (e) {
          console.warn('[GamePix] resume callback error:', e);
        }
      };
    }

    if (window.GamePix && window.GamePix.loaded) {
      try {
        window.GamePix.loaded().then(function () {
          console.log('[GamePix] SDK loaded confirmed.');
        });
      } catch (e) {}
    }
  },

  gpxTick: function (deltaTime) {
    // GamePix heartbeat tick
  },

  gpxInterstitialAd: function (onSuccess, onFail) {
    if (window.GamePix && window.GamePix.interstitialAd) {
      window.GamePix.interstitialAd().then(function (res) {
        if (res && res.success) {
          if (onSuccess) {{{ makeDynCall('v', 'onSuccess') }}}();
        } else {
          if (onFail) {{{ makeDynCall('v', 'onFail') }}}();
        }
      }).catch(function (err) {
        console.warn('[GamePix] Interstitial ad error:', err);
        if (onFail) {{{ makeDynCall('v', 'onFail') }}}();
      });
    } else {
      console.warn('[GamePix] SDK interstitialAd not found, executing fallback');
      if (onSuccess) {{{ makeDynCall('v', 'onSuccess') }}}();
    }
  },

  gpxRewardAd: function (onSuccess, onFail, prompt) {
    if (window.GamePix && window.GamePix.rewardAd) {
      window.GamePix.rewardAd().then(function (res) {
        if (res && res.success) {
          if (onSuccess) {{{ makeDynCall('v', 'onSuccess') }}}();
        } else {
          if (onFail) {{{ makeDynCall('v', 'onFail') }}}();
        }
      }).catch(function (err) {
        console.warn('[GamePix] Reward ad error:', err);
        if (onFail) {{{ makeDynCall('v', 'onFail') }}}();
      });
    } else {
      console.warn('[GamePix] SDK rewardAd not found, granting reward fallback');
      if (onSuccess) {{{ makeDynCall('v', 'onSuccess') }}}();
    }
  },

  gpxUpdateScore: function (score) {
    if (window.GamePix && window.GamePix.updateScore) {
      try {
        window.GamePix.updateScore(score);
      } catch (e) {}
    }
  },

  gpxHappyMoment: function () {
    if (window.GamePix && window.GamePix.happyMoment) {
      try {
        window.GamePix.happyMoment();
      } catch (e) {}
    }
  },

  gpxSadMoment: function () {
    if (window.GamePix && window.GamePix.sadMoment) {
      try {
        window.GamePix.sadMoment();
      } catch (e) {}
    }
  },

  gpxGetUser: function (onResult) {
    function sendUser(userObj) {
      var jsonStr = JSON.stringify(userObj || {});
      var length = lengthBytesUTF8(jsonStr) + 1;
      var buffer = _malloc(length);
      stringToUTF8(jsonStr, buffer, length);
      if (onResult) {{{ makeDynCall('vi', 'onResult') }}}(buffer);
      _free(buffer);
    }

    if (window.GamePix && window.GamePix.user) {
      window.GamePix.user().then(function (user) {
        sendUser(user);
      }).catch(function () {
        sendUser({});
      });
    } else {
      sendUser({});
    }
  },

  gpxRequestLogin: function (onResult) {
    var jsonStr = "{}";
    var length = lengthBytesUTF8(jsonStr) + 1;
    var buffer = _malloc(length);
    stringToUTF8(jsonStr, buffer, length);
    if (onResult) {{{ makeDynCall('vi', 'onResult') }}}(buffer);
    _free(buffer);
  },

  gpxShowBackpack: function (onResult) {
    var jsonStr = "{}";
    var length = lengthBytesUTF8(jsonStr) + 1;
    var buffer = _malloc(length);
    stringToUTF8(jsonStr, buffer, length);
    if (onResult) {{{ makeDynCall('vi', 'onResult') }}}(buffer);
    _free(buffer);
  },

  gpxSetAuthChangedCallback: function (onAuthChanged) {
  }
});
