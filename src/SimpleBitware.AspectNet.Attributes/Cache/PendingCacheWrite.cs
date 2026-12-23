namespace SimpleBitware.AspectNet.Attributes.Cache;

internal sealed record PendingCacheWrite(
    BoundedCache Cache,
    MemberExecutionReference Key,
    TimeSpan Duration,
    Type ReturnType
);
