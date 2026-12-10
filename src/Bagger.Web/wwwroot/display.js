// Full screen for the whole page, imported by C# (Bagger.Web.Interop.DisplayInterop). The document element goes full
// screen, not only the canvas, so the screens, the HUD and the touch controls stay visible. Older iPadOS Safari has
// only the webkit-prefixed API. Browsers grant full screen only during a user gesture; a refused request changes
// nothing and logs one warning. Whether the page is in full screen reaches C# with the viewport report (main.js).

const root = document.documentElement;

/** Whether the browser can put the page into full screen (false on iPhone Safari, which allows it only for video). */
export function isSupported() {
  return Boolean(document.fullscreenEnabled ?? document.webkitFullscreenEnabled);
}

/** Whether the page is in full screen now. */
export function isFullscreen() {
  return (document.fullscreenElement ?? document.webkitFullscreenElement ?? null) !== null;
}

/** Calls `handler` whenever the page enters or leaves full screen, also with the browser's own gesture or Escape. */
export function setChangeHandler(handler) {
  document.addEventListener('onfullscreenchange' in document ? 'fullscreenchange' : 'webkitfullscreenchange', handler);
}

/** Asks to put the page into full screen; does nothing visible when the browser refuses. */
export function requestFullscreen() {
  if (isFullscreen()) {
    return;
  }
  attempt('enter', root, root.requestFullscreen ?? root.webkitRequestFullscreen, { navigationUI: 'hide' });
}

/** Leaves full screen; does nothing when the page is not in full screen. */
export function exitFullscreen() {
  if (!isFullscreen()) {
    return;
  }
  attempt('leave', document, document.exitFullscreen ?? document.webkitExitFullscreen);
}

// Unprefixed methods return a promise that rejects when refused (no user gesture, a policy); prefixed ones return
// nothing. Either way the player sees nothing, and at most one warning per attempt is logged.
function attempt(what, target, method, options) {
  const warn = (error) => console.warn(`Could not ${what} full screen:`, error?.message ?? error);
  if (typeof method !== 'function') {
    warn('not supported');
    return;
  }
  try {
    const result = method.call(target, options);
    if (result && typeof result.catch === 'function') {
      result.catch(warn);
    }
  } catch (error) {
    warn(error);
  }
}
