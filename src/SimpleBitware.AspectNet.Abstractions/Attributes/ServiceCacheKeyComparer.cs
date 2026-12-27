namespace SimpleBitware.AspectNet.Abstractions.Attributes;

internal sealed class ServiceCacheKeyComparer : IEqualityComparer<ServiceCacheKey>
{
    public static readonly ServiceCacheKeyComparer Instance = new();

    public bool Equals(ServiceCacheKey x, ServiceCacheKey y) => x.ServiceType == y.ServiceType && ReferenceEquals(x.Provider, y.Provider);

    public int GetHashCode(ServiceCacheKey obj)
    {
        unchecked
        {
            return (obj.ServiceType.GetHashCode() * 397) ^ System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj.Provider);
        }
    }
}
