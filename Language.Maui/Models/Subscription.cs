using Language.Core.Events;
using Language.Core.Interfaces;

namespace Language.Maui.Models;

/// <summary>
/// Holds a weak reference to a control while observing changes to its language provider.
/// </summary>
internal sealed class Subscription : IDisposable
{
    private readonly WeakReference<BindableObject> target;
    private readonly ILanguagePackProvider provider;
    private bool disposed;

    public Subscription(BindableObject target, ILanguagePackProvider provider)
    {
        this.target = new WeakReference<BindableObject>(target);
        this.provider = provider;
        this.provider.PackChanged += OnPackChanged;
    }

    public void Dispose()
    {
        if (disposed) return;

        provider.PackChanged -= OnPackChanged;
        disposed = true;
    }

    private void OnPackChanged(object? sender, LanguagePackChangedEventArgs args)
    {
        if (disposed) return;

        if (!target.TryGetTarget(out BindableObject? currentTarget))
        {
            Dispose();

            return;
        }

        string? key = LanguageBinding.GetKey(currentTarget);

        if (!string.IsNullOrWhiteSpace(key)) LanguageBinding.ApplyValue(currentTarget, provider, key);
    }
}
