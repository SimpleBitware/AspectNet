using Microsoft.Extensions.Caching.Distributed;

namespace SimpleBitware.AspectNet.Aspects.DistributedCache;

internal sealed record PendingDistributedCacheWrite(
    IDistributedCache Cache,
    string Key,
    TimeSpan Duration,
    Type ValueType);
