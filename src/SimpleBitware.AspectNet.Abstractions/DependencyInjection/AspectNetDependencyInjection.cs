using SimpleBitware.AspectNet.Abstractions.Extensions.DependencyInjection;

namespace SimpleBitware.AspectNet.Abstractions.DependencyInjection;

/// <summary>
/// Provides dependency injection services for AspectNet aspects.
/// </summary>
/// <remarks>Aspects resolve their dependencies from the service provider registered through
/// <see cref="ServiceProviderExtensions.UseWithAspectNet"/>.
/// </remarks>
internal static class AspectNetDependencyInjection
{
    private static int nextId;
    private static readonly AsyncLocal<ScopeEntry?> ScopedEntry = new();
    
    public static IServiceProvider? Current => ScopedEntry.Value?.Provider ?? ServiceProvider;
    
    /// <summary>
    /// Gets or sets the service provider used to resolve aspect dependencies.
    /// </summary>
    /// <value>Defaults to <see langword="null"/> until a provider is registered.</value>
    public static IServiceProvider? ServiceProvider { private get; set; }
    
    public static IDisposable PushScoped(IServiceProvider provider)
    {
        
        if (provider is null) 
            throw new ArgumentNullException(nameof(provider));

        var previous = ScopedEntry.Value;
        var entry = new ScopeEntry(Interlocked.Increment(ref nextId), provider, previous);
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
