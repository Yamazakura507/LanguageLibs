namespace Language.PackEditor.Models
{
    /// <summary>
    /// Represents a localized value and its optional UI target declaration.
    /// </summary>
    public sealed class LanguagePackResourceDefinition
    {
        /// <summary>
        /// Gets or sets the localized value.
        /// </summary>
        public string Value { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the MAUI control type and bindable property to which this resource is assigned.
        /// </summary>
        public LanguagePackTargetDefinition? Target { get; set; }
    }
}
