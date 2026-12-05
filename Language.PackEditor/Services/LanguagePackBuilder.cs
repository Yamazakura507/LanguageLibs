using System.Text.Json;
using Language.PackEditor.Models;

namespace Language.PackEditor.Services;

/// <summary>
/// Creates a new JSON language pack using a fluent API.
/// </summary>
public sealed class LanguagePackBuilder
{
    private readonly LanguagePackDocument document;

    /// <summary>
    /// Initializes a builder for the specified language.
    /// </summary>
    /// <param name="languageCode">The language code, such as <c>en</c> or <c>ru-RU</c>.</param>
    /// <param name="displayName">The human-readable language name.</param>
    public LanguagePackBuilder(string languageCode, string displayName)
    {
        document = new LanguagePackDocument(languageCode, displayName);
    }

    /// <summary>
    /// Adds or replaces a resource with explicit control and property metadata.
    /// </summary>
    /// <param name="key">The case-sensitive dotted resource key.</param>
    /// <param name="value">The localized value.</param>
    /// <param name="targetType">The target control type, such as <c>Label</c>.</param>
    /// <param name="targetProperty">The target bindable property, such as <c>Text</c>.</param>
    /// <returns>The current builder.</returns>
    public LanguagePackBuilder SetResource(string key, string value, string targetType, string targetProperty)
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

        return this;
    }

    /// <summary>
    /// Adds or replaces a resource without target metadata. MAUI consumers must set
    /// <c>LanguageBinding.TargetProperty</c> explicitly when using this resource.
    /// </summary>
    /// <param name="key">The case-sensitive dotted resource key.</param>
    /// <param name="value">The localized value.</param>
    /// <returns>The current builder.</returns>
    public LanguagePackBuilder SetResource(string key, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);

        document.Resources[key] = new LanguagePackResourceDefinition { Value = value };

        return this;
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
    /// Builds a detached copy of the current document.
    /// </summary>
    /// <returns>A snapshot of the document.</returns>
    public LanguagePackDocument Build()
    {
        LanguagePackDocument copy = new(document.Language.Code, document.Language.Name);

        foreach ((string key, LanguagePackResourceDefinition resource) in document.Resources)
        {
            copy.Resources[key] = Clone(resource);
        }

        return copy;
    }

    /// <summary>
    /// Serializes the current document as JSON.
    /// </summary>
    /// <param name="writeIndented">Whether the JSON should be formatted with indentation.</param>
    /// <returns>The serialized JSON document.</returns>
    public string ToJson(bool writeIndented = true) => LanguagePackJson.Serialize(Build(), writeIndented);

    /// <summary>
    /// Writes the current JSON document to a writable stream.
    /// </summary>
    /// <param name="destination">The stream that receives the JSON bytes.</param>
    /// <param name="writeIndented">Whether to format the output with indentation.</param>
    /// <param name="cancellationToken">A token that can cancel the write.</param>
    public async Task WriteAsync(Stream destination, bool writeIndented = true, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);

        if (!destination.CanWrite) throw new ArgumentException("The destination stream must be writable.", nameof(destination));

        await JsonSerializer.SerializeAsync(destination, Build(), LanguagePackJson.CreateOptions(writeIndented), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Saves the current document to a file.
    /// </summary>
    /// <param name="path">The destination file path.</param>
    /// <param name="writeIndented">Whether to format the output with indentation.</param>
    /// <param name="cancellationToken">A token that can cancel the write.</param>
    public async Task SaveAsync(string path, bool writeIndented = true, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));

        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        await using FileStream stream = new(path, FileMode.Create, FileAccess.Write, FileShare.None);
        await WriteAsync(stream, writeIndented, cancellationToken).ConfigureAwait(false);
    }

    private static LanguagePackResourceDefinition Clone(LanguagePackResourceDefinition source) => new()
    {
        Value = source.Value,
        Target = source.Target is null ? null : new LanguagePackTargetDefinition 
        { 
            Type = source.Target.Type, 
            Property = source.Target.Property 
        }
    };
}
