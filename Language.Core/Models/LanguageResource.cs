namespace Language.Core.Models;

/// <summary>
/// Describes one localized resource and the optional MAUI target metadata associated with it.
/// </summary>
public sealed class LanguageResource
{
    /// <summary>
    /// Gets the translated text value.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Gets the control type name declared by the language pack, or <see langword="null"/> when the resource has no target metadata.
    /// </summary>
    public string? TargetType { get; }

    /// <summary>
    /// Gets the bindable property name declared by the language pack, or <see langword="null"/> when the resource has no target metadata.
    /// </summary>
    public string? TargetProperty { get; }

    /// <summary>
    /// Gets a value indicating whether this resource declares both a target control type and a target property.
    /// </summary>
    public bool HasTarget => TargetType is not null && TargetProperty is not null;

    /// <summary>
    /// Initializes a new localized resource.
    /// </summary>
    /// <param name="value">The translated text.</param>
    /// <param name="targetType">The control type name declared by the language pack, such as <c>Label</c>.</param>
    /// <param name="targetProperty">The bindable property name declared by the language pack, such as <c>Text</c> or <c>Placeholder</c>.</param>
    public LanguageResource(string value, string? targetType = null, string? targetProperty = null)
    {
        Value = value ?? throw new ArgumentNullException(nameof(value));

        if ((targetType is null) != (targetProperty is null))
            throw new ArgumentException("Target type and target property must either both be specified or both be omitted.");

        if (targetType is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(targetType);
            ArgumentException.ThrowIfNullOrWhiteSpace(targetProperty);
        }

        TargetType = targetType;
        TargetProperty = targetProperty;
    }
}
