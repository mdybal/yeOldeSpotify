// Injected into open.spotify.com before any page script runs.
// Reports player state to the host and exposes window.__shell.cmd(...) for taskbar buttons.
(() => {
  if (window.top !== window || window.__shell) return;

  // Capture Spotify's Media Session handlers so we can call them even if the DOM changes.
  const handlers = {};
  try {
    const ms = navigator.mediaSession;
    if (ms && ms.setActionHandler) {
      const orig = ms.setActionHandler.bind(ms);
      ms.setActionHandler = (action, handler) => {
        handlers[action] = handler;
        return orig(action, handler);
      };
    }
  } catch (_) { }

  // Track media elements the page plays (they may live outside the DOM).
  const media = new Set();
  try {
    const origPlay = HTMLMediaElement.prototype.play;
    HTMLMediaElement.prototype.play = function () {
      media.add(this);
      return origPlay.apply(this, arguments);
    };
  } catch (_) { }

  const q = id => document.querySelector(`[data-testid="${id}"]`);
  const text = el => (el && el.textContent || '').trim();

  const clickBtn = id => {
    const b = q(id);
    if (b && !b.disabled) { b.click(); return true; }
    return false;
  };
  const callHandler = action => {
    const h = handlers[action];
    if (!h) return false;
    try { h({ action }); return true; } catch (_) { return false; }
  };

  function isPlaying() {
    const ms = navigator.mediaSession;
    if (ms && (ms.playbackState === 'playing' || ms.playbackState === 'paused'))
      return ms.playbackState === 'playing';
    // Only trust raw media elements once a track is loaded (Spotify keeps helper elements around).
    if (ms && ms.metadata)
      for (const m of media) if (!m.paused && !m.ended && !m.muted && m.currentTime > 0) return true;
    // Last resort: English aria-label of the play/pause button.
    const b = q('control-button-playpause');
    return !!b && /^pause$/i.test(b.getAttribute('aria-label') || '');
  }

  function state() {
    const md = navigator.mediaSession && navigator.mediaSession.metadata;
    let title = (md && md.title) || text(q('context-item-info-title'));
    let artist = (md && md.artist) || text(q('context-item-info-artist'));
    return {
      ready: !!q('control-button-playpause') || !!md,
      // Nothing can be playing without a track (the logged-out bar shows a bogus "Pause" label).
      playing: !!(title || artist) && isPlaying(),
      title: title || '',
      artist: artist || ''
    };
  }

  window.__shell = {
    cmd(c) {
      switch (c) {
        case 'playpause':
          return clickBtn('control-button-playpause') || callHandler(isPlaying() ? 'pause' : 'play');
        case 'next':
          return clickBtn('control-button-skip-forward') || callHandler('nexttrack');
        case 'prev':
          return clickBtn('control-button-skip-back') || callHandler('previoustrack');
      }
      return false;
    },
    state
  };

  let last = '';
  const report = () => {
    try {
      const json = JSON.stringify(state());
      if (json !== last) { last = json; window.chrome.webview.postMessage(json); }
    } catch (_) { }
  };
  setInterval(report, 500);
  window.__shell.report = () => { last = ''; report(); };
})();
