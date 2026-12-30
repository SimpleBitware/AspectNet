using Microsoft.Extensions.Caching.Distributed;

namespace SimpleBitware.AspectNet.Aspects.DistributedCache.Runtime;

internal sealed record PendingDistributedCacheWrite(
    IDistributedCache Cache,
    string Key,
    TimeSpan Duration,
    Type ValueType);
