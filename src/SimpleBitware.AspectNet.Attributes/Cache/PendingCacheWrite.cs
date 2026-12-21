using Microsoft.Extensions.Caching.Memory;

namespace SimpleBitware.AspectNet.Attributes.Cache;

internal sealed record PendingCacheWrite(
    MemoryCache Cache,
    MemberExecutionReference Key,
    TimeSpan Duration,
    Type ReturnType
);
