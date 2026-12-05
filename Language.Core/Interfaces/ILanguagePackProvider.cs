using Language.Core.Events;
using Language.Core.Models;

namespace Language.Core.Interfaces;

/// <summary>
/// Provides read-only access to the currently active language pack and notifies subscribers when it changes.
/// </summary>
public interface ILanguagePackProvider
{
    /// <summary>
    /// Occurs after a language pack has been loaded successfully.
    /// </summary>
    event EventHandler<LanguagePackChangedEventArgs>? PackChanged;

    /// <summary>
    /// Gets the display name or source identifier of the active language pack.
    /// </summary>
    string CurrentPackName { get; }

    /// <summary>
    /// Gets the translated value for a key.
    /// </summary>
    /// <param name="key">The case-sensitive dotted key, for example <c>Home.Title</c>.</param>
    /// <param name="fallback">The value returned when the key is missing. The key itself is used when this value is omitted.</param>
    /// <returns>The translated value or the selected fallback.</returns>
    string GetString(string key, string? fallback = null);

    /// <summary>
    /// Attempts to resolve a key in the active language pack.
    /// </summary>
    /// <param name="key">The case-sensitive dotted key to resolve.</param>
    /// <param name="value">Receives the translated value when the key exists.</param>
    /// <returns><see langword="true"/> when the key exists; otherwise, <see langword="false"/>.</returns>
    bool TryGetString(string key, out string value);

    /// <summary>
    /// Attempts to resolve a complete resource, including optional control-type and bindable-property metadata.
    /// </summary>
    /// <param name="key">The case-sensitive resource key.</param>
    /// <param name="resource">Receives the resource when the key exists.</param>
    /// <returns><see langword="true"/> when the resource exists; otherwise, <see langword="false"/>.</returns>
    bool TryGetResource(string key, out LanguageResource resource);
}
