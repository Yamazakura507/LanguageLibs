namespace Language.PackEditor.Models
{
    /// <summary>
    /// Represents a validation message for a language pack.
    /// </summary>
    /// <param name="Code">A stable machine-readable issue code.</param>
    /// <param name="Message">A human-readable explanation.</param>
    /// <param name="ResourceKey">The affected resource key, when applicable.</param>
    public sealed record LanguagePackValidationIssue(string Code, string Message, string? ResourceKey = null);
}
