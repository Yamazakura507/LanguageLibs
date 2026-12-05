using System.Text.Json.Serialization;

namespace Language.PackEditor.Models
{
    /// <summary>
    /// Represents the editable JSON language-pack document.
    /// </summary>
    public sealed class LanguagePackDocument
    {
        /// <summary>
        /// Gets the current language-pack format identifier.
        /// </summary>
        public const string CurrentSchema = "language-pack/v1";

        /// <summary>
        /// Gets or sets the format identifier.
        /// </summary>
        [JsonPropertyName("$schema")]
        public string Schema { get; set; } = CurrentSchema;

        /// <summary>
        /// Gets or sets the language metadata.
        /// </summary>
        [JsonPropertyName("language")]
        public LanguagePackInfo Language { get; set; } = new();

        /// <summary>
        /// Gets the case-sensitive resources indexed by dotted keys.
        /// </summary>
        [JsonPropertyName("resources")]
        public Dictionary<string, LanguagePackResourceDefinition> Resources { get; } = new(StringComparer.Ordinal);

        /// <summary>
        /// Initializes an empty document.
        /// </summary>
        public LanguagePackDocument()
        {

        }

        /// <summary>
        /// Initializes a document with language metadata.
        /// </summary>
        /// <param name="languageCode">The language code, such as <c>en</c> or <c>ru-RU</c>.</param>
        /// <param name="displayName">The human-readable language name.</param>
        public LanguagePackDocument(string languageCode, string displayName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(languageCode);
            ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

            Language = new LanguagePackInfo
            {
                Code = languageCode,
                Name = displayName
            };
        }
    }
}
