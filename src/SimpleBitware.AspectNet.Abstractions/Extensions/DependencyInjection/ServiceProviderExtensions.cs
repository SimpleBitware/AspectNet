namespace SimpleBitware.AspectNet.Abstractions.Extensions.DependencyInjection;

/// <summary>
/// Provides dependency injection configuration for AspectNet.
/// </summary>
/// <remarks>Register the application service provider before invoking aspects that resolve services.</remarks>
public static class ServiceProviderExtensions
{
    /// <summary>
    /// Registers the service provider to be used by AspectNet for dependency resolution.
    /// </summary>
    /// <param name="serviceProvider">The service provider to register for AspectNet dependency resolution.</param>
    /// <returns>The same service provider instance for method chaining.</returns>
    /// <example>
    /// <code>
    /// services.BuildServiceProvider().UseAspectNet();
    /// </code>
    /// </example>
    public static IServiceProvider UseAspectNet(this IServiceProvider serviceProvider)
    {
        AspectNetDependencyInjection.ServiceProvider = serviceProvider;
        return serviceProvider;
    }
}
