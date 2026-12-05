using Language.Core.Events;
using Language.Core.Interfaces;
using System.ComponentModel;

namespace Language.Core.Models;

/// <summary>
/// Represents a live, observable translation reference that can be bound to a UI text property.
/// </summary>
public sealed class LocalizedText : INotifyPropertyChanged, IDisposable
{
    private readonly ILanguagePackProvider provider;
    private readonly string? fallback;
    private string key;
    private bool disposed;

    /// <summary>
    /// Occurs when <see cref="Key"/> or <see cref="Value"/> changes.
    /// </summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Gets or sets the translation key. Changing it immediately updates <see cref="Value"/>.
    /// </summary>
    public string Key
    {
        get => key;
        set
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);

            if (string.Equals(key, value, StringComparison.Ordinal)) return;

            key = value;

            OnPropertyChanged(nameof(Key));
            OnPropertyChanged(nameof(Value));
        }
    }

    /// <summary>
    /// Gets the current translated value. The value changes when the key or active pack changes.
    /// </summary>
    public string Value => provider.GetString(key, fallback);

    /// <summary>
    /// Initializes a live text reference for the supplied translation key.
    /// </summary>
    /// <param name="provider">The language-pack provider to observe.</param>
    /// <param name="key">The initial case-sensitive translation key.</param>
    /// <param name="fallback">The text returned when the key is missing.</param>
    public LocalizedText(ILanguagePackProvider provider, string key, string? fallback = null)
    {
        this.provider = provider ?? throw new ArgumentNullException(nameof(provider));

        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        this.key = key;
        this.fallback = fallback;
        this.provider.PackChanged += OnPackChanged;
    }

    /// <summary>
    /// Detaches this instance from its provider.
    /// </summary>
    public void Dispose()
    {
        if (disposed) return;

        provider.PackChanged -= OnPackChanged;
        disposed = true;
    }

    private void OnPackChanged(object? sender, LanguagePackChangedEventArgs args) => OnPropertyChanged(nameof(Value));

    private void OnPropertyChanged(string propertyName) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
