using SimpleBitware.AspectNet.Abstractions.Extensions.DependencyInjection;

namespace SimpleBitware.AspectNet.Abstractions.DependencyInjection;

/// <summary>
/// Provides dependency injection services for AspectNet aspects.
/// </summary>
/// <remarks>
/// Aspects resolve their dependencies from the service provider registered through <see cref="ServiceProviderExtensions.UseWithAspectNet"/>.
/// </remarks>
public static class AspectNetDependencyInjection
{
    private static readonly AsyncLocal<ScopeEntry?> ScopedEntry = new();
    
    /// <summary>
    /// Gets the current service provider used to resolve aspect dependencies.
    /// </summary>
    /// <returns>
    /// It returns the scoped service provider if available, otherwise the application (global) service provider.
    /// </returns>
    public static IServiceProvider? Current => ScopedEntry.Value?.Provider ?? ServiceProvider;
    
    /// <summary>
    /// Gets or sets the application (global) service provider used to resolve aspect dependencies.
    /// </summary>
    /// <value>Defaults to <see langword="null"/> until a provider is registered.</value>
    internal static IServiceProvider? ServiceProvider { private get; set; }
    
    internal static IDisposable PushScoped(IServiceProvider provider)
    {
        
        if (provider is null) 
            throw new ArgumentNullException(nameof(provider));

        var previous = ScopedEntry.Value;
        var entry = new ScopeEntry(provider, previous);
        ScopedEntry.Value = entry;
        return new PopScope(entry);
    }
    
    private sealed class PopScope(ScopeEntry entry) : IDisposable
    {
        private int disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
                return;

            if (ReferenceEquals(ScopedEntry.Value, entry))
                ScopedEntry.Value = entry.Previous;
        }
    }
}
