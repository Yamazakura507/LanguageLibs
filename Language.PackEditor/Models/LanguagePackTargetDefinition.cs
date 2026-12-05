namespace Language.PackEditor.Models
{
    /// <summary>
    /// Identifies the control type and bindable property for a resource.
    /// </summary>
    public sealed class LanguagePackTargetDefinition
    {
        /// <summary>
        /// Gets or sets the MAUI control type name, such as <c>Label</c> or <c>Entry</c>.
        /// </summary>
        public string Type { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the control's bindable property name, such as <c>Text</c> or <c>Placeholder</c>.
        /// </summary>
        public string Property { get; set; } = string.Empty;
    }
}
