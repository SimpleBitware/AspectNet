namespace SimpleBitware.AspectNet.Abstractions.Attributes;

internal class ServiceCacheKey(Type serviceType, IServiceProvider provider)
{
    public Type ServiceType { get; } = serviceType;
    public IServiceProvider Provider { get; } = provider;
}
