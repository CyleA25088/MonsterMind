// Full screen for the web build.
// Browsers only allow full screen from inside a real click handler, and Unity's own Screen.fullScreen
// can get refused ("not granted") and pop up an error box. So when the in-game button is pressed we
// wait for the mouse/finger to be released (a genuine user gesture) and toggle full screen right there,
// quietly ignoring a refusal instead of crashing.
mergeInto(LibraryManager.library, {
  MM_ToggleFullscreen: function () {
    var go = function () {
      document.removeEventListener('pointerup', go, true);
      document.removeEventListener('touchend', go, true);
      try {
        if (document.fullscreenElement || document.webkitFullscreenElement) {
          var exit = document.exitFullscreen || document.webkitExitFullscreen;
          if (exit) { var p = exit.call(document); if (p && p.catch) p.catch(function () {}); }
          return;
        }
        var el = Module['canvas'] || document.querySelector('#unity-canvas') || document.documentElement;
        var req = el.requestFullscreen || el.webkitRequestFullscreen;
        if (req) { var q = req.call(el); if (q && q.catch) q.catch(function (e) { console.warn('Full screen refused:', e); }); }
      } catch (e) { console.warn('Full screen failed:', e); }
    };
    document.addEventListener('pointerup', go, true);
    document.addEventListener('touchend', go, true);
  },

  // Phones held upright: on the next tap, go full screen and lock the screen sideways (landscape).
  // Android browsers allow the lock once in full screen; iPhones don't support locking, so there the
  // game just asks the player to turn the phone.
  MM_GoLandscape: function () {
    var go = function () {
      document.removeEventListener('pointerup', go, true);
      document.removeEventListener('touchend', go, true);
      var lock = function () {
        try {
          if (screen.orientation && screen.orientation.lock) {
            var l = screen.orientation.lock('landscape');
            if (l && l.catch) l.catch(function (e) { console.warn('Landscape lock refused:', e); });
          }
        } catch (e) { console.warn('Landscape lock failed:', e); }
      };
      try {
        if (document.fullscreenElement || document.webkitFullscreenElement) { lock(); return; }
        var el = document.documentElement;
        var req = el.requestFullscreen || el.webkitRequestFullscreen;
        if (req) {
          var q = req.call(el);
          if (q && q.then) q.then(lock).catch(function (e) { console.warn('Full screen refused:', e); lock(); });
          else lock();
        } else lock();
      } catch (e) { console.warn('Full screen failed:', e); lock(); }
    };
    document.addEventListener('pointerup', go, true);
    document.addEventListener('touchend', go, true);
  }
});
