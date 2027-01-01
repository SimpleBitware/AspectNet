using SimpleBitware.AspectNet.Abstractions;

namespace SimpleBitware.AspectNet.Aspects.Cache.Runtime;

internal sealed record PendingCacheWrite(
    BoundedCache Cache,
    MemberExecutionReference Key,
    TimeSpan Duration,
    Type ReturnType
);
