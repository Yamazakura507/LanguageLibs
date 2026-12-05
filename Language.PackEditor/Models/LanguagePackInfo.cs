namespace Language.PackEditor.Models
{
    /// <summary>
    /// Identifies the language represented by a pack.
    /// </summary>
    public sealed class LanguagePackInfo
    {
        /// <summary>
        /// Gets or sets the language code.
        /// </summary>
        public string Code { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the human-readable language name.
        /// </summary>
        public string Name { get; set; } = string.Empty;
    }
}
