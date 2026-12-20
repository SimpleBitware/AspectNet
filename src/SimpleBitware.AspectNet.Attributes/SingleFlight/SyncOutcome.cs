namespace SimpleBitware.AspectNet.Attributes.SingleFlight;

internal sealed record SyncOutcome(object? Value, Exception? Exception, bool IsFaulted);
