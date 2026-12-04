// Device pixels per CSS pixel of the Unity canvas (the template caps devicePixelRatio), so the HUD can size itself
// by what the player actually sees rather than by render pixels.
mergeInto(LibraryManager.library, {
  RushJS_CanvasPixelRatio: function () {
    var canvas = Module["canvas"];
    if (!canvas || !canvas.clientWidth) return 1;
    return canvas.width / canvas.clientWidth;
  },

  // 1 when the device is driven by touch first (phones, tablets, iPads that report a desktop Mac, Android in
  // "desktop site" mode). A touchscreen laptop has a fine primary pointer and returns 0.
  RushJS_IsTouchPrimary: function () {
    try {
      var n = navigator;
      if (window.matchMedia && window.matchMedia("(pointer: coarse)").matches) return 1;
      if (n.maxTouchPoints > 1 && /Macintosh/.test(n.userAgent)) return 1;
      if (n.maxTouchPoints > 0 && window.matchMedia && !window.matchMedia("(any-pointer: fine)").matches) return 1;
    } catch (e) {}
    return 0;
  },

  // 1 on a phone: touch first and a short screen side under 600 CSS px (iPads and other tablets are wider).
  RushJS_IsPhone: function () {
    try {
      var n = navigator;
      var touch = (window.matchMedia && window.matchMedia("(pointer: coarse)").matches) ||
        (n.maxTouchPoints > 1 && /Macintosh/.test(n.userAgent));
      var side = Math.min(screen.width || 0, screen.height || 0);
      return touch && side > 0 && side < 600 ? 1 : 0;
    } catch (e) {}
    return 0;
  },

  // Asks the browser for portrait or landscape (CannonSettings.phoneOrientation). Browsers only grant an orientation lock in
  // fullscreen (and iOS never), so this retries on every tap and whenever fullscreen changes; the game lays itself
  // out for whichever way the screen actually is when the lock never sticks.
  RushJS_PreferOrientation: function (portrait) {
    window.__rushOrientation = portrait ? "portrait" : "landscape";
    if (window.__rushOrientationHooked) return;
    window.__rushOrientationHooked = true;
    var locked = false;
    function tryLock() {
      if (locked) return;
      try {
        var o = screen.orientation;
        if (!o || !o.lock) return;
        var p = o.lock(window.__rushOrientation);
        if (p && p.then) p.then(function () { locked = true; }, function () {});
      } catch (e) {}
    }
    tryLock();
    document.addEventListener("pointerup", tryLock, true);
    document.addEventListener("fullscreenchange", function () { locked = false; tryLock(); });
  }
});
