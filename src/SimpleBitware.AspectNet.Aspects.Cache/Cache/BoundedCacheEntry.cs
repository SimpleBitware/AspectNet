namespace SimpleBitware.AspectNet.Aspects.Cache;

internal sealed record BoundedCacheEntry(object Key, object? Value, long SizeBytes, DateTimeOffset ExpiresAtUtc);
