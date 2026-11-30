// Suspends the game's audio while the page is hidden (phone lock screen, background tab, app switch) and brings it back
// when the page is shown again. Unity WebGL stops its main loop while the page is hidden, but its WebAudio context
// keeps playing, so the music would carry on over the lock screen.
// Unity 6 keeps that context in the WEBAudio object of its audio library (WebGLSupport/BuildTools/lib/Audio.js:
// WEBAudio.audioContext, a top-level var of the framework file, so plain jslib code can see it). Suspending the context
// is all that is needed: Unity's own statechange handler pauses every playing sound and resumes them when it runs again.
// Only a context this code suspended is resumed; one that never started (no user gesture yet) is left alone.
// iOS Safari reports "interrupted" while a call or the lock screen holds the audio; that counts as playing here.
mergeInto(LibraryManager.library, {
  RushJS_InstallAudioFocus: function () {
    if (typeof window === "undefined" || typeof document === "undefined") return;
    if (Module.rushAudioFocus) return; // install once per game instance

    // ours: this code suspended the context and owes it a resume; fights: re-suspends while hidden (capped)
    var focus = { ours: false, pageHidden: false, frozen: false, ctx: null, armed: false, fights: 0 };
    Module.rushAudioFocus = focus;
    var gestureEvents = ["touchend", "pointerup", "mousedown", "keydown", "click"];

    function swallow(promise) {
      if (promise && typeof promise.then === "function") promise.then(null, function () {});
    }

    // Looked up on every use: the context does not exist until Unity's audio starts, and the name may change
    function getContext() {
      var audio = null;
      try {
        if (typeof WEBAudio !== "undefined" && WEBAudio) audio = WEBAudio;
        else if (Module.WEBAudio) audio = Module.WEBAudio;
        else if (window.WEBAudio) audio = window.WEBAudio;
      } catch (e) {}
      var ctx = audio ? (audio.audioContext || audio["audioContext"]) : null;
      if (!ctx || typeof ctx.suspend !== "function" || typeof ctx.resume !== "function") return null;
      if (focus.ctx !== ctx) {
        focus.ctx = ctx;
        try { ctx.addEventListener("statechange", onStateChange); } catch (e) {}
      }
      return ctx;
    }

    function isHidden() {
      return focus.pageHidden || focus.frozen || document.visibilityState === "hidden";
    }

    function apply() {
      var ctx = getContext();
      if (!ctx) return;
      var state = ctx.state;
      if (isHidden()) {
        if (state === "running" || state === "interrupted") {
          focus.ours = true;
          try { swallow(ctx.suspend()); } catch (e) {}
        }
        return;
      }
      focus.fights = 0;
      if (!focus.ours) return;
      if (state === "running" || state === "closed") {
        settle();
        return;
      }
      resume(ctx);
      // iOS may only allow the resume from a tap, and Unity's own unlock listens to mousedown/touchstart only
      armGesture();
    }

    function resume(ctx) {
      try {
        var promise = ctx.resume();
        if (promise && typeof promise.then === "function") {
          promise.then(function () {
            if (isHidden()) apply(); // hidden again before it finished
            else if (ctx.state === "running") settle();
          }, function () {});
        }
      } catch (e) {}
    }

    function settle() {
      focus.ours = false;
      disarmGesture();
    }

    function onStateChange() {
      var ctx = focus.ctx;
      if (!ctx) return;
      if (isHidden()) {
        // Started again while hidden (a late resume, Unity's start-up retry): suspend it again, but never fight forever
        if (ctx.state === "running" && focus.fights < 4) {
          focus.fights++;
          apply();
        }
      } else if (focus.ours && ctx.state === "running") {
        settle();
      }
    }

    function onGesture() {
      if (!focus.ours) {
        disarmGesture();
        return;
      }
      if (isHidden()) return;
      var ctx = getContext();
      if (!ctx) return;
      if (ctx.state === "running" || ctx.state === "closed") settle();
      else resume(ctx);
    }

    function armGesture() {
      if (focus.armed) return;
      focus.armed = true;
      for (var i = 0; i < gestureEvents.length; i++)
        window.addEventListener(gestureEvents[i], onGesture, { capture: true, passive: true });
    }

    function disarmGesture() {
      if (!focus.armed) return;
      focus.armed = false;
      for (var i = 0; i < gestureEvents.length; i++)
        window.removeEventListener(gestureEvents[i], onGesture, { capture: true });
    }

    function onVisibility() {
      focus.pageHidden = document.visibilityState === "hidden";
      apply();
    }

    function onPageHide() {
      focus.pageHidden = true;
      apply();
    }

    function onPageShow() {
      focus.pageHidden = document.visibilityState === "hidden";
      focus.frozen = false;
      apply();
    }

    function onFreeze() {
      focus.frozen = true;
      apply();
    }

    function onResume() {
      focus.frozen = false;
      apply();
    }

    document.addEventListener("visibilitychange", onVisibility);
    window.addEventListener("pagehide", onPageHide);
    window.addEventListener("pageshow", onPageShow);
    // Page Lifecycle (Chromium): a background tab can be frozen and resumed without a visibility change
    document.addEventListener("freeze", onFreeze);
    document.addEventListener("resume", onResume);

    // Same clean-up hook Unity's own audio code uses when the instance quits
    if (Module.deinitializers) {
      Module.deinitializers.push(function () {
        document.removeEventListener("visibilitychange", onVisibility);
        window.removeEventListener("pagehide", onPageHide);
        window.removeEventListener("pageshow", onPageShow);
        document.removeEventListener("freeze", onFreeze);
        document.removeEventListener("resume", onResume);
        disarmGesture();
        if (focus.ctx) {
          try { focus.ctx.removeEventListener("statechange", onStateChange); } catch (e) {}
        }
        Module.rushAudioFocus = null;
      });
    }

    apply(); // the page may already be hidden
  }
});
