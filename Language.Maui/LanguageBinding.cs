using System.Runtime.CompilerServices;
using Language.Core.Interfaces;
using Language.Maui.Models;

namespace Language.Maui;

/// <summary>
/// Attaches a live language-pack key to a MAUI bindable property.
/// Common text controls use their conventional text property by default.
/// For another control or property, specify <c>TargetProperty</c> explicitly.
/// </summary>
public static class LanguageBinding
{
    private static readonly ConditionalWeakTable<BindableObject, Subscription> Subscriptions = new();

    /// <summary>
    /// Identifies the attached <c>Key</c> property.
    /// </summary>
    public static readonly BindableProperty KeyProperty = BindableProperty.CreateAttached(
        "Key",
        typeof(string),
        typeof(LanguageBinding),
        default(string),
        propertyChanged: OnBindingPropertyChanged);

    /// <summary>
    /// Identifies the attached <c>TargetProperty</c> property.
    /// </summary>
    public static readonly BindableProperty TargetPropertyProperty = BindableProperty.CreateAttached(
        "TargetProperty",
        typeof(BindableProperty),
        typeof(LanguageBinding),
        default(BindableProperty),
        propertyChanged: OnBindingPropertyChanged);

    /// <summary>
    /// Identifies the attached <c>Service</c> property.
    /// </summary>
    public static readonly BindableProperty ServiceProperty = BindableProperty.CreateAttached(
        "Service",
        typeof(ILanguagePackProvider),
        typeof(LanguageBinding),
        default(ILanguagePackProvider),
        propertyChanged: OnBindingPropertyChanged);

    /// <summary>
    /// Gets or sets the default provider used when a control does not set <c>Service</c> explicitly.
    /// Assign it once during application startup.
    /// </summary>
    public static ILanguagePackProvider? DefaultService { get; set; }

    /// <summary>
    /// Gets the translation key attached to a control.
    /// </summary>
    /// <param name="bindable">The target control.</param>
    public static string? GetKey(BindableObject bindable) => (string?)bindable.GetValue(KeyProperty);

    /// <summary>
    /// Sets the translation key attached to a control.
    /// Changing the key immediately resolves and applies the new value.
    /// </summary>
    /// <param name="bindable">The target control.</param>
    /// <param name="value">The case-sensitive dotted key.</param>
    public static void SetKey(BindableObject bindable, string? value) => bindable.SetValue(KeyProperty, value);

    /// <summary>
    /// Gets the bindable property that receives the translation.
    /// </summary>
    /// <param name="bindable">The target control.</param>
    public static BindableProperty? GetTargetProperty(BindableObject bindable) => (BindableProperty?)bindable.GetValue(TargetPropertyProperty);

    /// <summary>
    /// Sets the bindable property that receives the translation.
    /// Use this for controls whose text property cannot be inferred automatically.
    /// </summary>
    /// <param name="bindable">The target control.</param>
    /// <param name="value">The target control's text-related bindable property.</param>
    public static void SetTargetProperty(BindableObject bindable, BindableProperty? value) => bindable.SetValue(TargetPropertyProperty, value);

    /// <summary>
    /// Gets the provider override attached to a control.
    /// </summary>
    /// <param name="bindable">The target control.</param>
    public static ILanguagePackProvider? GetService(BindableObject bindable) => (ILanguagePackProvider?)bindable.GetValue(ServiceProperty);

    /// <summary>
    /// Sets a provider override for a control.
    /// When omitted, <see cref="DefaultService"/> is used.
    /// </summary>
    /// <param name="bindable">The target control.</param>
    /// <param name="value">The language-pack provider.</param>
    public static void SetService(BindableObject bindable, ILanguagePackProvider? value) => bindable.SetValue(ServiceProperty, value);

    private static void OnBindingPropertyChanged(BindableObject bindable, object oldValue, object newValue) => AttachOrRefresh(bindable);

    private static void AttachOrRefresh(BindableObject bindable)
    {
        if (Subscriptions.TryGetValue(bindable, out Subscription? oldSubscription))
        {
            oldSubscription.Dispose();
            Subscriptions.Remove(bindable);
        }

        ILanguagePackProvider? provider = GetService(bindable) ?? DefaultService;
        string? key = GetKey(bindable);
        BindableProperty? targetProperty = GetTargetProperty(bindable) ?? ResolveTargetProperty(bindable);

        if (provider is null || string.IsNullOrWhiteSpace(key) || targetProperty is null) return;

        Subscription subscription = new (bindable, provider);

        Subscriptions.Add(bindable, subscription);
        ApplyValue(bindable, provider, key, targetProperty);
    }

    internal static BindableProperty? ResolveTargetProperty(BindableObject bindable) => bindable switch
    {
        Label => Label.TextProperty,
        Button => Button.TextProperty,
        Entry => Entry.PlaceholderProperty,
        Editor => Editor.PlaceholderProperty,
        SearchBar => SearchBar.PlaceholderProperty,
        Picker => Picker.TitleProperty,
        ToolbarItem => ToolbarItem.TextProperty,
        MenuItem => MenuItem.TextProperty,
        Page => Page.TitleProperty,
        Span => Span.TextProperty,
        _ => null
    };

    internal static void ApplyValue(BindableObject bindable, ILanguagePackProvider provider, string key, BindableProperty targetProperty)
    {
        void Apply()
        {
            if (string.Equals(GetKey(bindable), key, StringComparison.Ordinal) &&
                ReferenceEquals(GetService(bindable) ?? DefaultService, provider) &&
                ReferenceEquals(GetTargetProperty(bindable) ?? ResolveTargetProperty(bindable), targetProperty))
            {
                bindable.SetValue(targetProperty, provider.GetString(key));
            }
        }

        IDispatcher? dispatcher = bindable.Dispatcher;

        if (dispatcher is not null && !dispatcher.IsDispatchRequired) Apply();
        else if (dispatcher is not null) dispatcher.Dispatch(Apply);
        else MainThread.BeginInvokeOnMainThread(Apply);
    }
}
