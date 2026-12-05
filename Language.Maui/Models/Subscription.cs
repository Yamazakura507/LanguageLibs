using Language.Core.Events;
using Language.Core.Interfaces;

namespace Language.Maui.Models
{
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

            if (!this.target.TryGetTarget(out BindableObject? target))
            {
                Dispose();

                return;
            }

            string? key = LanguageBinding.GetKey(target);

            BindableProperty? targetProperty = LanguageBinding.GetTargetProperty(target) ?? LanguageBinding.ResolveTargetProperty(target);

            if (!string.IsNullOrWhiteSpace(key) && targetProperty is not null)
            {
                LanguageBinding.ApplyValue(target, provider, key, targetProperty);
            }
        }
    }
}
