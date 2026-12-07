// Persistent key-value storage imported by C# (Bagger.Web.Interop.StorageInterop). Deliberately minimal,
// so the later saving system can build on it. localStorage may be unavailable (privacy settings, full
// quota); then reads return null and writes do nothing, and settings last for this visit only.

/** The value stored under `key`, or null. */
export function read(key) {
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}

/** Stores `value` under `key`. */
export function write(key, value) {
  try {
    localStorage.setItem(key, value);
  } catch {
    // Storage unavailable: keep playing without persistence.
  }
}
