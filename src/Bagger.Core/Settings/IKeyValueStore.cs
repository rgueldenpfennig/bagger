namespace Bagger.Core.Settings;

/// <summary>
/// Persistent string storage provided by the host (the browser's <c>localStorage</c> in Bagger.Web).
/// Deliberately minimal, so the later saving system (S7) can build on it.
/// </summary>
public interface IKeyValueStore
{
    /// <summary>The value stored under <paramref name="key"/>, or null when there is none (or storage is unavailable).</summary>
    string? Read(string key);

    /// <summary>Stores <paramref name="value"/> under <paramref name="key"/>; may silently do nothing when storage is unavailable.</summary>
    void Write(string key, string value);
}
