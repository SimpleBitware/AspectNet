namespace SimpleBitware.AspectNet.Aspects.Cache.Runtime;

internal sealed record BoundedCacheEntry(object Key, object? Value, long SizeBytes, DateTimeOffset ExpiresAtUtc);
