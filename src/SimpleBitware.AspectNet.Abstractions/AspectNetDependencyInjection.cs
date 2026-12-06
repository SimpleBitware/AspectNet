using Microsoft.Extensions.DependencyInjection;

namespace SimpleBitware.AspectNet.Abstractions;

/// <summary>
/// Provides dependency injection services for AspectNet aspects.
/// Allows aspects to resolve services from the application service provider.
/// </summary>
public static class AspectNetDependencyInjection
{
    /// <summary>
    /// Gets or sets the service provider used to resolve aspect dependencies.
    /// </summary>
    internal static IServiceProvider? ServiceProvider { get; set; }
}
