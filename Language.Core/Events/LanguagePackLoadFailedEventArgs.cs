namespace Language.Core.Events;

/// <summary>
/// Describes an error that occurred during an automatic language-pack reload.
/// </summary>
public sealed class LanguagePackLoadFailedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LanguagePackLoadFailedEventArgs"/> class.
    /// </summary>
    /// <param name="exception">The exception raised while loading the pack.</param>
    public LanguagePackLoadFailedEventArgs(Exception exception)
    {
        Exception = exception ?? throw new ArgumentNullException(nameof(exception));
    }

    /// <summary>
    /// Gets the exception raised while loading the pack.
    /// </summary>
    public Exception Exception { get; }
}
