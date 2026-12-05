namespace Language.Core.Events;

/// <summary>
/// Describes a successfully activated language pack.
/// </summary>
public sealed class LanguagePackChangedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LanguagePackChangedEventArgs"/> class.
    /// </summary>
    /// <param name="packName">The activated pack name or source identifier.</param>
    /// <param name="entryCount">The number of resolved keys in the pack.</param>
    public LanguagePackChangedEventArgs(string packName, int entryCount)
    {
        PackName = packName;
        EntryCount = entryCount;
        ChangedAtUtc = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Gets the activated pack name or source identifier.
    /// </summary>
    public string PackName { get; }

    /// <summary>
    /// Gets the number of resolved keys in the pack.
    /// </summary>
    public int EntryCount { get; }

    /// <summary>
    /// Gets the UTC time at which the pack became active.
    /// </summary>
    public DateTimeOffset ChangedAtUtc { get; }
}
