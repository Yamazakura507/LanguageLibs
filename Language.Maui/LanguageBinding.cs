using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Language.Core.Interfaces;
using Language.Core.Models;
using Language.Maui.Models;

namespace Language.Maui;

/// <summary>
/// Attaches a live language-pack key to a MAUI bindable property.
/// A resource may declare its target control type and property in JSON; an explicit <c>TargetProperty</c>
/// attached property can be used as an override.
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
    /// <param name="value">The case-sensitive resource key.</param>
    public static void SetKey(BindableObject bindable, string? value) => bindable.SetValue(KeyProperty, value);

    /// <summary>
    /// Gets an explicit bindable-property override attached to a control.
    /// </summary>
    /// <param name="bindable">The target control.</param>
    public static BindableProperty? GetTargetProperty(BindableObject bindable) => (BindableProperty?)bindable.GetValue(TargetPropertyProperty);

    /// <summary>
    /// Sets an explicit bindable-property override.
    /// This property takes precedence over target metadata declared in the language resource.
    /// </summary>
    /// <param name="bindable">The target control.</param>
    /// <param name="value">The bindable property that receives the translation.</param>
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

        if (provider is null || string.IsNullOrWhiteSpace(key)) return;

        Subscription subscription = new(bindable, provider);

        Subscriptions.Add(bindable, subscription);
        ApplyValue(bindable, provider, key);
    }

    internal static void ApplyValue(BindableObject bindable, ILanguagePackProvider provider, string key)
    {
        if (!TryResolveTargetProperty(bindable, provider, key, out BindableProperty? targetProperty, out LanguageResource? resource) 
            || targetProperty is null 
            || resource is null) return;

        string value = resource.Value;

        void Apply()
        {
            if (string.Equals(GetKey(bindable), key, StringComparison.Ordinal) 
                && ReferenceEquals(GetService(bindable) ?? DefaultService, provider) 
                && TryResolveTargetProperty(bindable, provider, key, out BindableProperty? currentProperty, out _) 
                && ReferenceEquals(currentProperty, targetProperty)) bindable.SetValue(targetProperty, value);
        }

        IDispatcher? dispatcher = bindable.Dispatcher;

        if (dispatcher is not null && !dispatcher.IsDispatchRequired) Apply();
        else if (dispatcher is not null) dispatcher.Dispatch(Apply);
        else MainThread.BeginInvokeOnMainThread(Apply);
    }

    private static bool TryResolveTargetProperty(
        BindableObject bindable,
        ILanguagePackProvider provider,
        string key,
        out BindableProperty? targetProperty,
        out LanguageResource? resource)
    {
        targetProperty = null;
        resource = null;

        if (!provider.TryGetResource(key, out LanguageResource foundResource)) return false;

        resource = foundResource;

        BindableProperty? explicitProperty = GetTargetProperty(bindable);

        if (explicitProperty is not null)
        {
            if (explicitProperty.ReturnType != typeof(string))
            {
                Debug.WriteLine($"LanguageBinding: '{explicitProperty.PropertyName}' must be a string property.");

                return false;
            }

            targetProperty = explicitProperty;

            return true;
        }

        if (!foundResource.HasTarget)
        {
            Debug.WriteLine($"LanguageBinding: resource '{key}' has no target metadata. Set LanguageBinding.TargetProperty explicitly or add target.type and target.property to JSON.");
            
            return false;
        }

        targetProperty = ResolveTargetProperty(bindable, foundResource.TargetType!, foundResource.TargetProperty!);

        return targetProperty is not null;
    }

    private static BindableProperty? ResolveTargetProperty(BindableObject bindable, string targetTypeName, string targetPropertyName)
    {
        Type? targetType = FindTargetType(bindable.GetType(), targetTypeName);

        if (targetType is null)
        {
            Debug.WriteLine($"LanguageBinding: target type '{targetTypeName}' is not assignable from '{bindable.GetType().FullName}'.");
            
            return null;
        }

        string staticPropertyName = $"{targetPropertyName}Property";
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy;
        object? metadataValue = targetType.GetField(staticPropertyName, flags)?.GetValue(null) ?? targetType.GetProperty(staticPropertyName, flags)?.GetValue(null);

        if (metadataValue is not BindableProperty bindableProperty || !string.Equals(bindableProperty.PropertyName, targetPropertyName, StringComparison.Ordinal))
        {
            Debug.WriteLine($"LanguageBinding: '{targetTypeName}.{targetPropertyName}' is not a public MAUI BindableProperty.");
            
            return null;
        }
        if (bindableProperty.ReturnType != typeof(string))
        {
            Debug.WriteLine($"LanguageBinding: '{targetTypeName}.{targetPropertyName}' is not a string property.");
            
            return null;
        }

        return bindableProperty;
    }

    private static Type? FindTargetType(Type actualType, string targetTypeName)
    {
        for (Type? current = actualType; current is not null && typeof(BindableObject).IsAssignableFrom(current); current = current.BaseType)
        {
            if (string.Equals(current.Name, targetTypeName, StringComparison.Ordinal) ||
                string.Equals(current.FullName, targetTypeName, StringComparison.Ordinal)) return current;
        }

        Type? resolvedType = Type.GetType(targetTypeName, throwOnError: false);

        if (resolvedType is not null && resolvedType.IsAssignableFrom(actualType) &&
            typeof(BindableObject).IsAssignableFrom(resolvedType)) return resolvedType;

        return null;
    }
}
