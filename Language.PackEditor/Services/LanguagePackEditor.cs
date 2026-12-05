using System.Text.Json;
using Language.PackEditor.Models;

namespace Language.PackEditor.Services;

/// <summary>
/// Opens, modifies, validates and saves an existing JSON language pack.
/// </summary>
public sealed class LanguagePackEditor
{
    private readonly LanguagePackDocument document;

    /// <summary>
    /// Initializes an editor for an existing document.
    /// </summary>
    /// <param name="document">The document to edit.</param>
    public LanguagePackEditor(LanguagePackDocument document)
    {
        this.document = document ?? throw new ArgumentNullException(nameof(document));
    }

    /// <summary>
    /// Gets the document being edited.
    /// </summary>
    public LanguagePackDocument Document => document;

    /// <summary>
    /// Opens a language pack from JSON.
    /// Modern resource descriptors and legacy nested string dictionaries are accepted.
    /// </summary>
    /// <param name="json">The JSON document.</param>
    /// <returns>An editor for the parsed document.</returns>
    public static LanguagePackEditor FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        using JsonDocument parsed = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip
        });

        JsonElement root = parsed.RootElement;

        if (root.ValueKind != JsonValueKind.Object) throw new JsonException("A language pack must have a JSON object at its root.");

        string code = ReadMetadata(root, "code") ?? "und";
        string name = ReadMetadata(root, "name") ?? code;

        LanguagePackDocument document = new(code, name);

        bool hasResources = root.TryGetProperty("resources", out JsonElement resourceRoot);

        if (!hasResources) resourceRoot = root;
        if (resourceRoot.ValueKind != JsonValueKind.Object) throw new JsonException("The 'resources' member must be a JSON object.");

        foreach (JsonProperty property in resourceRoot.EnumerateObject())
        {
            if (!hasResources && property.Name is "$schema" or "language" or "$language" or "$displayName" or "metadata") continue;

            AddParsedResource(property.Value, property.Name, document.Resources);
        }

        return new LanguagePackEditor(document);
    }

    /// <summary>
    /// Reads a language pack from a readable stream. The stream remains open after this method returns.
    /// </summary>
    /// <param name="source">The stream containing the JSON document.</param>
    /// <param name="cancellationToken">A token that can cancel the read.</param>
    /// <returns>An editor for the parsed document.</returns>
    public static async Task<LanguagePackEditor> FromStreamAsync(Stream source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);

        using StreamReader reader = new(source, leaveOpen: true);
        string json = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);

        return FromJson(json);
    }

    /// <summary>
    /// Sets or replaces a resource together with its UI target metadata.
    /// </summary>
    /// <param name="key">The case-sensitive dotted resource key.</param>
    /// <param name="value">The localized value.</param>
    /// <param name="targetType">The target control type.</param>
    /// <param name="targetProperty">The target bindable property name.</param>
    public void SetResource(string key, string value, string targetType, string targetProperty)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetType);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetProperty);

        document.Resources[key] = new LanguagePackResourceDefinition
        {
            Value = value,
            Target = new LanguagePackTargetDefinition { Type = targetType, Property = targetProperty }
        };
    }

    /// <summary>
    /// Sets or replaces a resource without UI target metadata.
    /// </summary>
    /// <param name="key">The case-sensitive resource key.</param>
    /// <param name="value">The localized value.</param>
    public void SetResource(string key, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);

        document.Resources[key] = new LanguagePackResourceDefinition { Value = value };
    }

    /// <summary>
    /// Removes a resource.
    /// </summary>
    /// <param name="key">The case-sensitive resource key.</param>
    /// <returns><see langword="true"/> when the resource was removed.</returns>
    public bool RemoveResource(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return document.Resources.Remove(key);
    }

    /// <summary>
    /// Renames a resource while preserving its translated value and target metadata.
    /// </summary>
    /// <param name="oldKey">The current resource key.</param>
    /// <param name="newKey">The new resource key.</param>
    public void RenameResource(string oldKey, string newKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(oldKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(newKey);

        if (!document.Resources.TryGetValue(oldKey, out LanguagePackResourceDefinition? resource)) throw new KeyNotFoundException($"Resource '{oldKey}' was not found.");
        if (document.Resources.ContainsKey(newKey)) throw new InvalidOperationException($"Resource '{newKey}' already exists.");

        document.Resources.Remove(oldKey);
        document.Resources.Add(newKey, resource);
    }

    /// <summary>
    /// Attempts to get an existing resource.
    /// </summary>
    /// <param name="key">The case-sensitive resource key.</param>
    /// <param name="resource">Receives the resource when found.</param>
    /// <returns><see langword="true"/> when the resource exists.</returns>
    public bool TryGetResource(string key, out LanguagePackResourceDefinition resource)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return document.Resources.TryGetValue(key, out resource!);
    }

    /// <summary>
    /// Validates the current document.
    /// </summary>
    /// <returns>The validation result.</returns>
    public LanguagePackValidationResult Validate() => LanguagePackValidator.Validate(document);

    /// <summary>
    /// Serializes the current document as JSON.
    /// </summary>
    /// <param name="writeIndented">Whether to indent the output.</param>
    /// <returns>The updated JSON document.</returns>
    public string ToJson(bool writeIndented = true) => LanguagePackJson.Serialize(document, writeIndented);

    /// <summary>
    /// Saves the current document to a file.
    /// </summary>
    /// <param name="path">The destination file path.</param>
    /// <param name="writeIndented">Whether to indent the output.</param>
    /// <param name="cancellationToken">A token that can cancel the write.</param>
    public async Task SaveAsync(string path, bool writeIndented = true, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));

        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        await using FileStream stream = new(path, FileMode.Create, FileAccess.Write, FileShare.None);
        await JsonSerializer.SerializeAsync(stream, document, LanguagePackJson.CreateOptions(writeIndented), cancellationToken).ConfigureAwait(false);
    }

    private static string? ReadMetadata(JsonElement root, string propertyName)
    {
        if (root.TryGetProperty("language", out JsonElement language) &&
            language.ValueKind == JsonValueKind.Object &&
            language.TryGetProperty(propertyName, out JsonElement value) &&
            value.ValueKind == JsonValueKind.String) return value.GetString();

        return null;
    }

    private static void AddParsedResource(JsonElement element, string key, IDictionary<string, LanguagePackResourceDefinition> resources)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (element.TryGetProperty("value", out JsonElement valueElement))
                {
                    if (valueElement.ValueKind is not (JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False))
                        throw new JsonException($"Resource '{key}' must have a scalar 'value'.");

                    string value = valueElement.ValueKind == JsonValueKind.String ? valueElement.GetString() ?? string.Empty : valueElement.GetRawText();

                    LanguagePackTargetDefinition? targetDefinition = null;

                    if (element.TryGetProperty("target", out JsonElement target) && target.ValueKind == JsonValueKind.Object)
                    {
                        targetDefinition = new LanguagePackTargetDefinition
                        {
                            Type = target.TryGetProperty("type", out JsonElement type) ? type.GetString() ?? string.Empty : string.Empty,
                            Property = target.TryGetProperty("property", out JsonElement property) ? property.GetString() ?? string.Empty : string.Empty
                        };
                    }

                    resources[key] = new LanguagePackResourceDefinition { Value = value, Target = targetDefinition };
                }
                else
                {
                    foreach (JsonProperty child in element.EnumerateObject()) AddParsedResource(child.Value, $"{key}.{child.Name}", resources);
                }
                break;
            case JsonValueKind.String:
                resources[key] = new LanguagePackResourceDefinition { Value = element.GetString() ?? string.Empty };
                break;
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
            case JsonValueKind.Array:
                resources[key] = new LanguagePackResourceDefinition { Value = element.GetRawText() };
                break;
        }
    }
}
