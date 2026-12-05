using System.Text.Json.Serialization;
using System.Text.Json;

namespace Language.PackEditor.Models
{
    /// <summary>
    /// Contains the JSON options shared by the pack creator and editor.
    /// </summary>
    internal static class LanguagePackJson
    {
        /// <summary>
        /// Creates serializer options for a language-pack document.
        /// </summary>
        /// <param name="writeIndented">Whether to format JSON with indentation.</param>
        /// <returns>Configured serializer options.</returns>
        public static JsonSerializerOptions CreateOptions(bool writeIndented) => new()
        {
            WriteIndented = writeIndented,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        /// <summary>
        /// Serializes a language-pack document.
        /// </summary>
        /// <param name="document">The document to serialize.</param>
        /// <param name="writeIndented">Whether to format JSON with indentation.</param>
        /// <returns>The JSON document.</returns>
        public static string Serialize(LanguagePackDocument document, bool writeIndented) => JsonSerializer.Serialize(document, CreateOptions(writeIndented));
    }
}
