namespace SimpleBitware.AspectNet.Abstractions;

/// <summary>
/// Provides dependency injection services for AspectNet aspects.
/// Allows aspects to resolve services from the application service provider.
/// </summary>
internal static class AspectNetDependencyInjection
{
    /// <summary>
    /// Gets or sets the service provider used to resolve aspect dependencies.
    /// </summary>
    public static IServiceProvider? ServiceProvider { get; set; }
}
