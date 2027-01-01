using Microsoft.Extensions.DependencyInjection;
using SimpleBitware.AspectNet.Abstractions.DependencyInjection;

namespace SimpleBitware.AspectNet.Abstractions.Extensions.DependencyInjection;

/// <summary>
/// Provides dependency injection configuration for AspectNet.
/// </summary>
/// <remarks>Registers the scoped service provider before invoking aspects that resolve services.</remarks>
public static class ScopedServiceExtensions
{
    /// <summary>
    /// Registers the scoped service provider to be used by AspectNet for dependency resolution.
    /// </summary>
    /// <remarks>
    /// Registered scope must be disposed when leaving the scope otherwise it will leak to other aspects.
    /// Usage inside a "using" block is recommended.
    /// </remarks>
    /// <param name="serviceScope">The scope to register for AspectNet dependency resolution.</param>
    /// <returns>The same service scope instance for method chaining.</returns>
    /// <example>
    /// <code>
    /// serviceProvider.CreatedScope().UseWithAspectNet();
    /// </code>
    /// </example>
    public static IServiceScope UseWithAspectNet(this IServiceScope serviceScope)
    {
        return serviceScope is null 
            ? throw new ArgumentNullException(nameof(serviceScope)) 
            : new AspectNetServiceScope(serviceScope);
    }

    private sealed class AspectNetServiceScope(IServiceScope serviceScope) : IServiceScope
    {
        private readonly IDisposable ambientPop = AspectNetDependencyInjection.PushScoped(serviceScope.ServiceProvider);
        private int disposed;

        public IServiceProvider ServiceProvider => serviceScope.ServiceProvider;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
                return;

            // Pop ambient pointer first, then dispose the underlying DI scope.
            ambientPop.Dispose();
            serviceScope.Dispose();
        }
    }
}
