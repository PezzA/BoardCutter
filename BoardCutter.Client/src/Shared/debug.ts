const storageKey = "boardcutter.debug";

/**
 * Debug mode, for developer-only visuals (e.g. 2048's input-lock border).
 * Turn on with `?debug=1` on any page and off with `?debug=0`; the choice is remembered in this browser.
 */
export const debug: boolean = (() => {
  try {
    const param = new URLSearchParams(window.location.search).get("debug");
    if (param !== null) {
      const on = param !== "0" && param !== "false";
      if (on) localStorage.setItem(storageKey, "1");
      else localStorage.removeItem(storageKey);
      return on;
    }
    return localStorage.getItem(storageKey) === "1";
  } catch {
    return false; // storage unavailable (e.g. blocked)
  }
})();
