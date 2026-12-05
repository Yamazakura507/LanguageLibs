namespace Language.PackEditor.Models
{
    /// <summary>
    /// Contains all validation issues found in a language-pack document.
    /// </summary>
    public sealed class LanguagePackValidationResult
    {
        /// <summary>
        /// Initializes a validation result.
        /// </summary>
        /// <param name="issues">The issues discovered by the validator.</param>
        public LanguagePackValidationResult(IEnumerable<LanguagePackValidationIssue> issues)
        {
            Issues = issues?.ToArray() ?? throw new ArgumentNullException(nameof(issues));
        }

        /// <summary>
        /// Gets the validation issues.
        /// </summary>
        public IReadOnlyList<LanguagePackValidationIssue> Issues { get; }

        /// <summary>
        /// Gets whether the document passed validation.
        /// </summary>
        public bool IsValid => Issues.Count == 0;
    }
}
