namespace SimpleBitware.AspectNet.Abstractions;

/// <summary>
/// Provides dependency injection services for AspectNet aspects.
/// </summary>
/// <remarks>Aspects resolve their dependencies from the service provider registered through
/// <see cref="SimpleBitware.AspectNet.Abstractions.Extensions.DependencyInjection.ServiceProviderExtensions.UseAspectNet"/>.
/// </remarks>
internal static class AspectNetDependencyInjection
{
    /// <summary>
    /// Gets or sets the service provider used to resolve aspect dependencies.
    /// </summary>
    /// <value>Defaults to <see langword="null"/> until a provider is registered.</value>
    public static IServiceProvider? ServiceProvider { get; set; }
}
