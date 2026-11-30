// Hands each tracked game event (GameEvents.Track, one flat JSON object) to the page:
//  - pushed to window.dataLayer when the page has one (Google Tag Manager / GA4 pick it up as a custom event),
//  - kept in window.cannonCityEvents (the last 300), for a test harness or a quick look in the console,
//  - dispatched as a "cannoncity:event" DOM event on window, with the object as its detail.
// Nothing here talks to a server by itself; the page decides what to do with the events.
mergeInto(LibraryManager.library, {
  RushJS_TrackEvent: function (jsonPtr) {
    if (typeof window === "undefined") return;
    var json = UTF8ToString(jsonPtr);
    var data;
    try { data = JSON.parse(json); } catch (e) { return; }
    try {
      var log = window.cannonCityEvents || (window.cannonCityEvents = []);
      log.push(data);
      if (log.length > 300) log.splice(0, log.length - 300);
      if (window.dataLayer && typeof window.dataLayer.push === "function") {
        var entry = { event: "cc_" + data.event };
        for (var k in data) if (k !== "event") entry["cc_" + k] = data[k];
        window.dataLayer.push(entry);
      }
      if (typeof window.CustomEvent === "function") window.dispatchEvent(new CustomEvent("cannoncity:event", { detail: data }));
    } catch (e) {}
  }
});
